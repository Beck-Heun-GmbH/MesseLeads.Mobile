using System.Diagnostics;
using MesseLeads.Mobile.Localization;
using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.Services;

public sealed class LocalAiService : ILocalAiService
{
    private readonly QwenBusinessCardService _qwenService;
    private readonly HeuristicBusinessCardService _fallbackService;
    private readonly LocalLlmModelService _modelService;
    private readonly ILocalLlmRuntime _runtime;
    private readonly LocalLlmOptions _options;

    public LocalAiService(
        QwenBusinessCardService qwenService,
        HeuristicBusinessCardService fallbackService,
        LocalLlmModelService modelService,
        ILocalLlmRuntime runtime,
        LocalLlmOptions options)
    {
        _options = options;
        _qwenService = qwenService;
        _fallbackService = fallbackService;
        _modelService = modelService;
        _runtime = runtime;
    }

    public async Task<BusinessCardAiResult> ReadBusinessCardAsync(
        string? ocrText,
        BusinessCardSide side = BusinessCardSide.Front,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ocrText))
        {
            return new BusinessCardAiResult
            {
                RawText = ocrText ?? "",
                Engine = LocalizationService.Current.Get("Analysis_EngineNoInput"),
                DiagnosticError = LocalizationService.Current.Get("Analysis_NoOcrText")
            };
        }

        var totalWatch = Stopwatch.StartNew();

        if (_qwenService.IsRuntimeAvailable)
        {
            // Eigene Quelle fuer den Abbruch des Modells: Bei Zeitueberschreitung
            // und bei Abbruch durch den Benutzer soll es aufhoeren zu rechnen,
            // statt im Hintergrund weiter Akku zu kosten. Nicht entsorgt, weil
            // der verworfene Lauf ihr Token noch halten kann.
            var abort = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            try
            {
                return await _qwenService
                    .ReadBusinessCardAsync(ocrText, side, abort.Token)
                    .WaitAsync(_options.AnalysisTimeout, cancellationToken);
            }
            catch (Exception ex)
            {
                abort.Cancel();

                // Abbruch heisst hier: nicht laenger auf das Modell warten. Die
                // lokalen Regeln brauchen Millisekunden und liefern trotzdem
                // ein Ergebnis, mit dem der Benutzer weiterarbeiten kann.
                var cancelled = cancellationToken.IsCancellationRequested;
                var fallback = _fallbackService.Read(ocrText);
                var modelState = await _modelService.GetStateAsync(CancellationToken.None);
                totalWatch.Stop();

                fallback.Engine = LocalizationService.Current.Get(
                    cancelled ? "Analysis_EngineLocalRulesAfterCancel"
                    : ex is TimeoutException ? "Analysis_EngineLocalRulesAfterTimeout"
                    : "Analysis_EngineLocalRulesAfterAiError");
                fallback.NativeRuntimeAvailable = true;
                fallback.UsedFallback = true;
                fallback.ModelStatus = modelState.StatusText;
                fallback.ModelSizeBytes = modelState.SizeBytes;
                fallback.ModelPath = modelState.ModelPath;
                fallback.DiagnosticError = $"{ex.GetType().Name}: {ex.Message}";
                fallback.TotalDurationMs = totalWatch.ElapsedMilliseconds;
                return fallback;
            }
        }

        var result = _fallbackService.Read(ocrText);
        var state = await _modelService.GetStateAsync(cancellationToken);
        totalWatch.Stop();

        result.Engine = LocalizationService.Current.Get("Analysis_EngineLocalRules");
        result.NativeRuntimeAvailable = false;
        result.UsedFallback = true;
        result.ModelStatus = state.StatusText;
        result.ModelSizeBytes = state.SizeBytes;
        result.ModelPath = state.ModelPath;
#if IOS
        result.DiagnosticError = _runtime.AvailabilityError ??
            "Die native llama.cpp-Runtime konnte nicht geladen oder initialisiert werden.";
#else
        result.DiagnosticError = _runtime.AvailabilityError ??
            "Die native llama.cpp-Runtime ist fuer diese Plattform nicht aktiviert.";
#endif
        result.TotalDurationMs = totalWatch.ElapsedMilliseconds;
        return result;
    }
}

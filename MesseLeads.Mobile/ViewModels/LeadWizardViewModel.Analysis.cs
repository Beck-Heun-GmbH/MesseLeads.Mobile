using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services;

namespace MesseLeads.Mobile.ViewModels;

/// <summary>
/// Auswertung der Kartenvorderseite und Diagnose fuer Admins.
/// </summary>
public partial class LeadWizardViewModel
{
    [RelayCommand]
    private async Task AnalyzeBusinessCardPhotoAsync()
    {
        await AnalyzeBusinessCardPhotoCoreAsync(advanceAfterSuccess: false);
    }

    private async Task<bool> AnalyzeBusinessCardPhotoCoreAsync(bool advanceAfterSuccess)
    {
        if (Lead is null)
        {
            return false;
        }

        if (IsAnalyzingBusinessCard)
        {
            return false;
        }

        using var reading = BeginBusinessCardReading();

        try
        {
            IsBusy = true;
            IsAnalyzingBusinessCard = true;
            AiStatusText = Texts.Get("Analysis_PhotoReading");
            ImageStatusText = Texts.Get("Analysis_PhotoAnalysing");
            UpdateStep();

            var image = await _imageService.GetLatestBusinessCardImageAsync(Lead.LocalId);

            if (image is null || string.IsNullOrWhiteSpace(image.LocalFilePath))
            {
                AiStatusText = Texts.Get("Analysis_NoPhoto");
                ImageStatusText = Texts.Get("Analysis_NoPhoto");
                await MoveAfterFailedAutomaticBusinessCardAnalysisAsync(advanceAfterSuccess);
                return false;
            }

            ClearAiExecutionDiagnostics();
            var ocrWatch = System.Diagnostics.Stopwatch.StartNew();
            var rawText = await _visionService.ReadBusinessCardAsync(image.LocalFilePath);
            ocrWatch.Stop();

            if (string.IsNullOrWhiteSpace(rawText))
            {
                AiStatusText = Texts.Get("Analysis_NoText");
                ImageStatusText = Texts.Get("Analysis_NoText");
                await MoveAfterFailedAutomaticBusinessCardAnalysisAsync(advanceAfterSuccess);
                return false;
            }

            OcrRawText = rawText;
            AiStatusText = Texts.Get("Analysis_TextRecognised");

            var result = await _localAiService.ReadBusinessCardAsync(
                rawText,
                BusinessCardSide.Front,
                reading.Token);
            result.OcrDurationMs = ocrWatch.ElapsedMilliseconds;
            ApplyAiDiagnostics(result);

            ApplyAnalysisResult(result);

            AiStatusText = Texts.Format("Analysis_DoneFormat", result.Engine);
            ImageStatusText = Texts.Get("Analysis_PhotoDone");

            await SaveAsync();

            if (advanceAfterSuccess)
            {
                await MoveAfterAutomaticBusinessCardAnalysisAsync();
            }

            return true;
        }
        catch (Exception ex)
        {
            HasAiError = true;
            AiErrorText = $"{ex.GetType().Name}: {ex.Message}";
            AiStatusText = Texts.Format("Analysis_ErrorFormat", ex.Message);
            ImageStatusText = Texts.Format("Analysis_ErrorFormat", ex.Message);

            if (advanceAfterSuccess)
            {
                await MoveAfterAutomaticBusinessCardAnalysisAsync();
            }

            return false;
        }
        finally
        {
            EndBusinessCardReading(reading);
            IsAnalyzingBusinessCard = false;
            IsBusy = false;
            UpdateStep();
        }
    }

    /// <summary>
    /// Abbruch fuer das laufende Auslesen von Vorder- oder Rueckseite.
    /// </summary>
    private CancellationTokenSource? _readingCancellation;

    private CancellationTokenSource BeginBusinessCardReading()
    {
        var source = new CancellationTokenSource();
        _readingCancellation = source;
        IsBusinessCardReadingCancelling = false;
        return source;
    }

    private void EndBusinessCardReading(CancellationTokenSource source)
    {
        if (ReferenceEquals(_readingCancellation, source))
        {
            _readingCancellation = null;
        }

        IsBusinessCardReadingCancelling = false;
    }

    /// <summary>Wahr zwischen dem Tipp auf Abbrechen und dem Ende des Laufs.</summary>
    [ObservableProperty]
    private bool isBusinessCardReadingCancelling;

    /// <summary>
    /// Wartet nicht laenger auf das Sprachmodell. Die Felder fuellen dann die
    /// lokalen Regeln; sie brauchen Millisekunden.
    /// </summary>
    [RelayCommand]
    private void CancelBusinessCardReading()
    {
        if (_readingCancellation is not { IsCancellationRequested: false } source)
        {
            return;
        }

        IsBusinessCardReadingCancelling = true;
        AiStatusText = Texts.Get("Analysis_Cancelling");
        source.Cancel();
    }

    /// <summary>
    /// Was die letzte Auswertung in welches Feld geschrieben hat.
    /// </summary>
    private readonly Dictionary<string, string> _analysisValues = [];

    /// <summary>
    /// Uebernimmt das Ergebnis einer Kartenauswertung in die Felder.
    /// </summary>
    /// <remarks>
    /// Frueher ueberschrieb jede Auswertung alles, was sie fand - auch Felder,
    /// die der Benutzer gerade korrigiert hatte. Die lokalen Regeln setzen
    /// ausserdem immer "Deutschland", eine erneute Analyse warf also auch ein
    /// bewusst gewaehltes Land weg.
    ///
    /// Jetzt fuellt sie leere Felder und ersetzt nur, was eine fruehere
    /// Auswertung eingetragen hat und seitdem unveraendert ist. Was der
    /// Benutzer selbst eingegeben oder geaendert hat, bleibt stehen; weicht
    /// das Ergebnis davon ab, darf der Benutzer waehlen.
    /// </remarks>
    private void ApplyAnalysisResult(BusinessCardAiResult result)
    {
        MergeContactFields(ContactFields.From(result), ContactMergeMode.Analysis, ContactFieldSource.CardText, _analysisValues);
    }

    private async Task MoveAfterFailedAutomaticBusinessCardAnalysisAsync(bool shouldMove)
    {
        if (!shouldMove)
        {
            return;
        }

        await MoveAfterAutomaticBusinessCardAnalysisAsync();
    }

    private async Task MoveAfterAutomaticBusinessCardAnalysisAsync()
    {
        var targetKind = IsAdmin
            ? LeadWizardStepKind.AnalyzeImage
            : LeadWizardStepKind.Contact;

        var targetIndex = _steps.FindIndex(x => x.Kind == targetKind);
        if (targetIndex < 0)
        {
            return;
        }

        StepIndex = targetIndex;
        UpdateStep();
        await EnsureCurrentStepDataLoadedAsync();
    }

    [RelayCommand]
    private async Task RunLocalAiAsync()
    {
        if (Lead is null)
        {
            return;
        }

        try
        {
            AiStatusText = Texts.Get("Analysis_LocalAiRunning");

            // Übergangslösung:
            // Bis echte OCR/LLM angebunden ist, nutzen wir hier testweise vorhandenen OCR-Text.
            // Später kommt hier: Bild -> OCR/Vision-Modell -> Rohtext -> LLM.
            var inputText = string.IsNullOrWhiteSpace(OcrRawText)
                ? BuildTemporaryTextFromCurrentFields()
                : OcrRawText;

            ClearAiExecutionDiagnostics();
            var result = await _localAiService.ReadBusinessCardAsync(inputText);
            ApplyAiDiagnostics(result);

            ApplyAnalysisResult(result);

            AiStatusText = Texts.Format("Analysis_FieldsAppliedFormat", result.Engine);

            await SaveAsync();
        }
        catch (Exception ex)
        {
            HasAiError = true;
            AiErrorText = $"{ex.GetType().Name}: {ex.Message}";
            AiStatusText = Texts.Format("Analysis_AiErrorFormat", ex.Message);
        }
    }

    private async Task RefreshAiDiagnosticsAsync()
    {
        try
        {
            var snapshot = await _aiDiagnosticsService.GetSnapshotAsync();
            AiRuntimeStatus = snapshot.RuntimeStatus;
            AiModelStatus = snapshot.ModelStatus;
            AiModelPath = snapshot.ModelPath;
        }
        catch (Exception ex)
        {
            AiRuntimeStatus = Texts.Get("Analysis_RuntimeStatusUnknown");
            AiModelStatus = Texts.Get("Analysis_ModelStatusUnknown");
            AiErrorText = Texts.Format("Analysis_DiagnosticsErrorFormat", ex.GetType().Name, ex.Message);
            HasAiError = true;
        }
    }

    private void ClearAiExecutionDiagnostics()
    {
        AiEngineText = Texts.Get("Analysis_Running");
        AiTimingText = Texts.Get("Analysis_TimingRunning");
        AiRawResponse = string.Empty;
        AiParsedJson = string.Empty;
        AiErrorText = string.Empty;
        HasAiRawResponse = false;
        HasAiParsedJson = false;
        HasAiError = false;
    }

    private void ApplyAiDiagnostics(BusinessCardAiResult result)
    {
        AiEngineText = result.UsedFallback
            ? Texts.Format("Analysis_EngineFallbackFormat", result.Engine)
            : result.Engine;

        AiRuntimeStatus = Texts.Get(result.NativeRuntimeAvailable
            ? "Analysis_RuntimeAvailable"
            : "Analysis_RuntimeUnavailable");

        if (!string.IsNullOrWhiteSpace(result.ModelStatus))
        {
            AiModelStatus = result.ModelStatus;
        }

        if (!string.IsNullOrWhiteSpace(result.ModelPath))
        {
            AiModelPath = result.ModelPath;
        }

        AiRawResponse = result.GeneratedText;
        AiParsedJson = result.ParsedJson;
        AiErrorText = result.DiagnosticError ?? string.Empty;
        HasAiRawResponse = !string.IsNullOrWhiteSpace(AiRawResponse);
        HasAiParsedJson = !string.IsNullOrWhiteSpace(AiParsedJson);
        HasAiError = !string.IsNullOrWhiteSpace(AiErrorText);

        var timings = new List<string>();
        if (result.OcrDurationMs > 0) timings.Add(Texts.Format("Analysis_TimingOcrFormat", FormatDuration(result.OcrDurationMs)));
        if (result.ModelPreparationDurationMs > 0) timings.Add(Texts.Format("Analysis_TimingModelFormat", FormatDuration(result.ModelPreparationDurationMs)));
        if (result.InferenceDurationMs > 0) timings.Add(Texts.Format("Analysis_TimingInferenceFormat", FormatDuration(result.InferenceDurationMs)));
        if (result.JsonParsingDurationMs > 0) timings.Add(Texts.Format("Analysis_TimingJsonFormat", FormatDuration(result.JsonParsingDurationMs)));
        if (result.TotalDurationMs > 0) timings.Add(Texts.Format("Analysis_TimingTotalFormat", FormatDuration(result.TotalDurationMs)));
        if (result.PromptLength > 0) timings.Add(Texts.Format("Analysis_TimingPromptFormat", result.PromptLength.ToString("N0")));

        AiTimingText = timings.Count > 0
            ? string.Join(" · ", timings)
            : Texts.Get("Analysis_NoTiming");
    }

    private static string FormatDuration(long milliseconds)
    {
        return milliseconds < 1000
            ? $"{milliseconds} ms"
            : $"{milliseconds / 1000d:0.00} s";
    }

    private string BuildTemporaryTextFromCurrentFields()
    {
        return string.Join(Environment.NewLine, new[]
        {
        FirstName,
        LastName,
        Company,
        JobTitle,
        Email,
        Phone,
        Mobile,
        Website,
        Street,
        ZipCode,
        City,
        Country
    }.Where(x => !string.IsNullOrWhiteSpace(x)));
    }

    private async Task EnsureAiDiagnosticsLoadedAsync()
    {
        if (_aiDiagnosticsLoaded)
        {
            return;
        }

        await RefreshAiDiagnosticsAsync();
        _aiDiagnosticsLoaded = true;
    }
}

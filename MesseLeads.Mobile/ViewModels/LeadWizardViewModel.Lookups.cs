using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services;

namespace MesseLeads.Mobile.ViewModels;

/// <summary>
/// Auswahlbereiche aus den Stammdaten und der Folgetermin.
/// </summary>
public partial class LeadWizardViewModel
{
    [RelayCommand]
    private async Task ToggleSelectionAsync(SelectableLookupItem? item)
    {
        if (item is null)
        {
            return;
        }

        item.IsSelected = !item.IsSelected;

        // Einfachauswahl: der Server nimmt hoechstens einen Eintrag des Bereichs an.
        if (item.IsSelected && item.IsSingleSelection)
        {
            ClearOtherSelections(item);
        }

        await SaveAsync();
    }

    private void ClearOtherSelections(SelectableLookupItem chosen)
    {
        if (!_itemsByGroup.TryGetValue(chosen.Group, out var items))
        {
            return;
        }

        foreach (var other in items)
        {
            if (!ReferenceEquals(other, chosen))
            {
                other.IsSelected = false;
            }
        }
    }

    [RelayCommand]
    private async Task ToggleOptionAsync(SelectableLookupOption? option)
    {
        if (option is null)
        {
            return;
        }

        option.IsSelected = !option.IsSelected;
        option.Owner?.RefreshSelectionState();
        await SaveAsync();
    }

    [RelayCommand]
    private async Task ChooseOptionAAsync(SelectableLookupItem? item)
    {
        if (item is null)
        {
            return;
        }

        item.SelectedOption = item.SelectedOption == item.OptionA ? null : item.OptionA;
        item.IsSelected = !string.IsNullOrEmpty(item.SelectedOption);
        await SaveAsync();
    }

    [RelayCommand]
    private async Task ChooseOptionBAsync(SelectableLookupItem? item)
    {
        if (item is null)
        {
            return;
        }

        item.SelectedOption = item.SelectedOption == item.OptionB ? null : item.OptionB;
        item.IsSelected = !string.IsNullOrEmpty(item.SelectedOption);
        await SaveAsync();
    }

    [RelayCommand]
    private async Task SaveTextAsync()
    {
        await SaveAsync();
    }

    private async Task LoadLookupItemsAsync()
    {
        _itemsByGroup.Clear();

        foreach (var group in _lookupGroups)
        {
            var items = new ObservableCollection<SelectableLookupItem>();
            await AddLookupGroupAsync(group, items);
            _itemsByGroup[group.Key] = items;
        }

        UpdateCurrentLookupGroup();
        UpdateLookupDownloadPrompt();
    }

    private void UpdateCurrentLookupGroup()
    {
        var step = StepIndex >= 0 && StepIndex < _steps.Count
            ? _steps[StepIndex]
            : null;

        var groupKey = step?.Kind == LeadWizardStepKind.LookupGroup
            ? step.GroupKey
            : null;

        CurrentLookupItems = groupKey is not null && _itemsByGroup.TryGetValue(groupKey, out var items)
            ? items
            : [];

        CurrentGroupIsSingleSelection = CurrentLookupItems.Any(x => x.IsSingleSelection);
        CurrentGroupIsRequired = FindLookupGroup(groupKey)?.IsRequired == true;
        CurrentGroupRequiredHint = Texts.Get(CurrentGroupIsSingleSelection
            ? "Lookup_GroupRequiredHint"
            : "Lookup_GroupRequiredAnyHint");
        ShowFollowUpNotes = groupKey == FollowUpGroupKey;
        UpdateFollowUpAppointmentVisibility();
    }

    private void UpdateFollowUpAppointmentVisibility()
    {
        ShowFollowUpAppointment = ShowFollowUpNotes && CurrentLookupItems.Any(IsFollowUpSelected);
    }

    private LocalLookupGroup? FindLookupGroup(string? groupKey) =>
        groupKey is null ? null : _lookupGroups.FirstOrDefault(x => x.Key == groupKey);

    /// <summary>
    /// Pflichtangaben eines Auswahlbereichs, die noch fehlen.
    /// </summary>
    /// <remarks>
    /// Der Bereich kann als Ganzes Pflicht sein: Dann muss irgendein Eintrag
    /// einen Wert tragen, und die Meldung nennt den Bereich. Wo nur ein
    /// Eintrag waehlbar ist, bleibt es dabei - dort zaehlt allein, ob etwas
    /// gewaehlt ist.
    ///
    /// Davon unabhaengig traegt jeder einzelne Eintrag seine eigene Pflicht
    /// und wird fuer sich geprueft: das Ankreuzfeld muss gesetzt, die
    /// Mehrfachauswahl bedient, das Entweder-oder entschieden und das
    /// Textfeld beschriftet sein.
    ///
    /// Ohne heruntergeladene Stammdaten gibt es nichts zu erzwingen; dann
    /// haelt die Pruefung niemanden auf.
    /// </remarks>
    private IReadOnlyList<string> FindMissingLookupEntries(string? groupKey, bool markEntries = true)
    {
        if (groupKey is null ||
            !_itemsByGroup.TryGetValue(groupKey, out var items) ||
            items.Count == 0 ||
            FindLookupGroup(groupKey) is not { } group)
        {
            return [];
        }

        if (group.IsSingleSelection)
        {
            return group.IsRequired && !items.Any(x => x.IsSelected)
                ? [Texts.Localize(group.Label, group.LabelEn)]
                : [];
        }

        var missing = new List<string>();

        foreach (var item in items.Where(x => x.IsRequired && !x.HasValue))
        {
            if (markEntries)
            {
                item.HasRequiredError = true;
            }

            missing.Add(item.DisplayLabel);
        }

        // Der Bereich als Ganzes verlangt nur, dass irgendwo ein Wert steht.
        // Ist schon ein einzelner Eintrag angemahnt, fuehrt dessen Wert den
        // Bereich mit heraus - dann bleibt die Meldung ungenannt, statt
        // dieselbe Luecke ein zweites Mal zu nennen.
        if (group.IsRequired && missing.Count == 0 && !items.Any(x => x.HasValue))
        {
            missing.Add(Texts.Localize(group.Label, group.LabelEn));
        }

        return missing;
    }

    private string FormatMissingLookupEntries(IReadOnlyList<string> missing) =>
        Texts.Format("Wizard_MissingRequiredFieldsFormat", string.Join(", ", missing));

    /// <summary>
    /// Prueft die Pflichtangaben aller Auswahlbereiche vor dem Speichern.
    /// </summary>
    /// <remarks>
    /// Der Benutzer kann einen Bereich ueberspringen, indem er den Lead aus
    /// einem spaeteren Schritt heraus speichert. Fehlt dort etwas, fuehrt ihn
    /// die Pruefung auf den Bereich zurueck - die Meldung allein auf der
    /// Zusammenfassung sagte ihm nicht, wohin.
    /// </remarks>
    private async Task<bool> CheckRequiredLookupsBeforeFinishAsync()
    {
        await EnsureLookupItemsLoadedAsync();

        for (var index = 0; index < _steps.Count; index++)
        {
            if (_steps[index].Kind != LeadWizardStepKind.LookupGroup)
            {
                continue;
            }

            if (FindMissingLookupEntries(_steps[index].GroupKey, markEntries: false) is not { Count: > 0 })
            {
                continue;
            }

            if (StepIndex != index)
            {
                StepIndex = index;
                UpdateStep();
                await EnsureCurrentStepDataLoadedAsync();
            }

            // Erst nach dem Schrittwechsel markieren und melden: Ein neuer
            // Schritt beginnt ohne Beanstandung und raeumt beides wieder weg.
            RequiredFieldsError = FormatMissingLookupEntries(
                FindMissingLookupEntries(_steps[index].GroupKey));

            return false;
        }

        return true;
    }

    private static bool IsFollowUpSelected(SelectableLookupItem item) =>
        item.ShowText ? !string.IsNullOrWhiteSpace(item.TextValue) : item.IsSelected;

    private async Task EnsureLookupItemsLoadedAsync()
    {
        if (_lookupItemsLoaded)
        {
            return;
        }

        await LoadLookupItemsAsync();
        LoadSelectionsFromLead();
        _lookupItemsLoaded = true;
        UpdateLookupDownloadPrompt();
    }

    [RelayCommand]
    private async Task DownloadLookupsAsync()
    {
        if (IsDownloadingLookups)
        {
            return;
        }

        try
        {
            IsDownloadingLookups = true;
            LookupDownloadText = Texts.Get("Settings_MasterDataLoading");

            var count = await _lookupSyncService.DownloadAsync();
            _lookupGroups = await _lookupSyncService.GetGroupsAsync(Lead?.TradeFairKey);
            RebuildStepsPreservingPosition();
            _lookupItemsLoaded = false;
            await EnsureLookupItemsLoadedAsync();

            LookupDownloadText = count == 0
                ? Texts.Get("Lookup_NoneFromServer")
                : Texts.Format("Settings_MasterDataDownloadedFormat", count);
        }
        catch (Exception ex)
        {
            LookupDownloadText = Texts.Format("Lookup_DownloadFailedFormat", ex.Message);
        }
        finally
        {
            IsDownloadingLookups = false;
            UpdateLookupDownloadPrompt();
        }
    }

    private static bool RequiresLookupItems(LeadWizardStepKind kind)
    {
        // Die Zusammenfassung zeigt die gewaehlten Eintraege, braucht die
        // Stammdaten also auch - etwa wenn ein Entwurf direkt dort weitergeht.
        return kind is LeadWizardStepKind.LookupGroup or LeadWizardStepKind.Summary;
    }

    private async Task AddLookupGroupAsync(
        LocalLookupGroup group,
        ObservableCollection<SelectableLookupItem> target)
    {
        var items = await _lookupSyncService.GetByGroupAsync(group.Key, Lead?.TradeFairKey);

        foreach (var item in items)
        {
            var selectable = new SelectableLookupItem
            {
                Group = item.Group,
                Key = item.Key,
                Label = item.Label,
                LabelEn = item.LabelEn,
                FieldType = item.FieldType,
                OptionA = item.OptionA,
                OptionAEn = item.OptionAEn,
                OptionB = item.OptionB,
                OptionBEn = item.OptionBEn,
                IsSingleSelection = group.IsSingleSelection,
                IsRequired = item.IsRequired
            };

            selectable.SetOptions(
                LocalLookupItem.ParseOptions(item.Options),
                LocalLookupItem.ParseOptionsKeepEmpty(item.OptionsEn));

            if (group.Key == FollowUpGroupKey)
            {
                selectable.PropertyChanged += (_, args) =>
                {
                    if (args.PropertyName is nameof(SelectableLookupItem.IsSelected) or nameof(SelectableLookupItem.TextValue))
                    {
                        UpdateFollowUpAppointmentVisibility();
                    }
                };
            }

            target.Add(selectable);
        }
    }

    private void LoadSelectionsFromLead()
    {
        if (Lead is null || string.IsNullOrWhiteSpace(Lead.SelectionsJson))
        {
            return;
        }

        var selections = ReadSavedSelections();
        foreach (var items in _itemsByGroup.Values)
        {
            ApplySelections(items, selections);
        }

        UpdateFollowUpAppointmentVisibility();
    }

    private List<LocalSelection> ReadSavedSelections()
    {
        try
        {
            return JsonSerializer.Deserialize<List<LocalSelection>>(Lead?.SelectionsJson ?? "[]") ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static void ApplySelections(
        IEnumerable<SelectableLookupItem> items,
        IEnumerable<LocalSelection> selections)
    {
        foreach (var item in items)
        {
            if (item.HasOptions && !item.IsSingleSelection)
            {
                var chosen = selections
                    .Where(x => x.Group == item.Group && x.Key == item.Key)
                    .Select(x => x.Value)
                    .ToList();

                foreach (var option in item.Options)
                {
                    option.IsSelected = chosen.Contains(option.Value);
                }

                item.RefreshSelectionState();
                continue;
            }

            var selection = selections.FirstOrDefault(x =>
                x.Group == item.Group &&
                x.Key == item.Key);

            if (selection is null)
            {
                continue;
            }

            if (item.IsSingleSelection)
            {
                item.IsSelected = true;
                continue;
            }

            switch (item.FieldType)
            {
                case 1: // Entweder-oder
                    item.SelectedOption = selection.Value;
                    item.IsSelected = !string.IsNullOrEmpty(selection.Value);
                    break;

                case 2: // Textfeld
                    item.TextValue = selection.Value;
                    item.IsSelected = !string.IsNullOrEmpty(selection.Value);
                    break;

                default: // Auswahl
                    item.IsSelected = true;
                    break;
            }
        }

        KeepOnlyFirstSelection(items);
    }

    /// <summary>
    /// Entwuerfe koennen aus einer Zeit stammen, in der der Bereich noch
    /// Mehrfachauswahl war. Dann bleibt der erste gewaehlte Eintrag stehen.
    /// </summary>
    private static void KeepOnlyFirstSelection(IEnumerable<SelectableLookupItem> items)
    {
        var alreadySelected = false;

        foreach (var item in items)
        {
            if (!item.IsSingleSelection || !item.IsSelected)
            {
                continue;
            }

            item.IsSelected = !alreadySelected;
            alreadySelected = true;
        }
    }

    private string BuildSelectionsJson()
    {
        var selections = new List<LocalSelection>();

        foreach (var items in _itemsByGroup.Values)
        {
            AddSelected(items, selections);
        }

        if (!_itemsByGroup.TryGetValue(FollowUpGroupKey, out var followUpItems) || followUpItems.Count == 0)
        {
            selections.AddRange(ReadSavedSelections().Where(x => x.Group == FollowUpGroupKey));
        }

        return JsonSerializer.Serialize(selections);
    }

    private static void AddSelected(
        IEnumerable<SelectableLookupItem> source,
        ICollection<LocalSelection> target)
    {
        foreach (var item in source)
        {
            // Mehrfachauswahl: je gewaehlter Option eine eigene Auswahl - so nimmt
            // der Server sie auch aus dem Self-Service-Portal entgegen.
            if (item.IsSingleSelection)
            {
                if (item.IsSelected)
                {
                    target.Add(new LocalSelection
                    {
                        Group = item.Group,
                        Key = item.Key,
                        Value = item.Label
                    });
                }

                continue;
            }

            if (item.HasOptions)
            {
                foreach (var option in item.Options.Where(x => x.IsSelected))
                {
                    target.Add(new LocalSelection
                    {
                        Group = item.Group,
                        Key = item.Key,
                        Value = option.Value
                    });
                }

                continue;
            }

            switch (item.FieldType)
            {
                case 1: // Entweder-oder
                    if (!string.IsNullOrWhiteSpace(item.SelectedOption))
                    {
                        target.Add(new LocalSelection
                        {
                            Group = item.Group,
                            Key = item.Key,
                            Value = item.SelectedOption
                        });
                    }
                    break;

                case 2: // Textfeld
                    if (!string.IsNullOrWhiteSpace(item.TextValue))
                    {
                        target.Add(new LocalSelection
                        {
                            Group = item.Group,
                            Key = item.Key,
                            Value = item.TextValue.Trim()
                        });
                    }
                    break;

                default: // Auswahl
                    if (item.IsSelected)
                    {
                        target.Add(new LocalSelection
                        {
                            Group = item.Group,
                            Key = item.Key,
                            Value = item.Label
                        });
                    }
                    break;
            }
        }
    }
}

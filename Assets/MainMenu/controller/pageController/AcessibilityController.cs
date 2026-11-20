using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;


public class AccessibilitySettingsController
{
    private const string PlayerPrefsKey = "AccessibilitySettings_Json";
    private const string HasInitializedKey = "AccessibilitySettings_Initialized";

    private readonly SectionAccessibilityView _view;

    // État actuellement édité à l'écran
    private AccessibilitySettingsData workingData;

    // Copie de ce qui est réellement persisté dans PlayerPrefs (sert pour "Annuler")
    private AccessibilitySettingsData persistedData;

    // Champs modifiés depuis le dernier chargement / la dernière sauvegarde
    private readonly HashSet<AccessibilityField> _modifiedFieldsSet = new HashSet<AccessibilityField>();
    private AccessibilityField[] _modifiedFieldsArray = Array.Empty<AccessibilityField>();

    private bool _isSyncingUI;

    public AccessibilitySettingsData CurrentData => workingData;

    /// <summary>
    /// Tableau exposé des champs modifiés depuis le dernier état persisté.
    /// </summary>
    public AccessibilityField[] ModifiedFields => _modifiedFieldsArray;

    public bool HasUnsavedChanges => _modifiedFieldsArray.Length > 0;

    public AccessibilitySettingsController(SectionAccessibilityView view)
    {
        _view = view ?? throw new ArgumentNullException(nameof(view));
    }

    public void Initialize()
    {
        EnsureDefaultPlayerPrefsExists();
        LoadFromPlayerPrefs();
        RegisterCallbacks();
        SyncUIToData(workingData);
        RefreshModifiedFieldsArray();
    }

    /// <summary>
    /// Crée et sauvegarde les valeurs par défaut dans PlayerPrefs si c'est la première fois.
    /// </summary>
    public void EnsureDefaultPlayerPrefsExists()
    {
        bool alreadyInitialized = PlayerPrefs.GetInt(HasInitializedKey, 0) == 1;
        bool hasData = PlayerPrefs.HasKey(PlayerPrefsKey);

        if (!alreadyInitialized || !hasData)
        {
            AccessibilitySettingsData defaults = AccessibilitySettingsData.CreateDefault();
            SaveToPlayerPrefs(defaults);
            PlayerPrefs.SetInt(HasInitializedKey, 1);
            PlayerPrefs.Save();
        }
    }

    /// <summary>
    /// Charge l'état persisté depuis PlayerPrefs et initialise l'état de travail.
    /// </summary>
    public void LoadFromPlayerPrefs()
    {
        EnsureDefaultPlayerPrefsExists();

        string json = PlayerPrefs.GetString(PlayerPrefsKey, string.Empty);
        AccessibilitySettingsData loaded = string.IsNullOrEmpty(json)
            ? AccessibilitySettingsData.CreateDefault()
            : JsonUtility.FromJson<AccessibilitySettingsData>(json) ?? AccessibilitySettingsData.CreateDefault();

        persistedData = loaded.Clone();
        workingData = loaded.Clone();

        _modifiedFieldsSet.Clear();
        RefreshModifiedFieldsArray();
    }

    /// <summary>
    /// Valide et persiste les modifications courantes dans PlayerPrefs.
    /// </summary>
    public void ApplyAndSave()
    {
        persistedData = workingData.Clone();
        SaveToPlayerPrefs(persistedData);
        PlayerPrefs.Save();

        _modifiedFieldsSet.Clear();
        RefreshModifiedFieldsArray();
        ApplySettingsToGame(persistedData);
    }

    /// <summary>
    /// Annule uniquement les champs présents dans le tableau des champs modifiés
    /// en restaurant leur valeur depuis _persistedData.
    /// </summary>
    public void CancelModifications()
    {
        if (_modifiedFieldsArray.Length == 0) return;

        foreach (AccessibilityField field in _modifiedFieldsArray)
        {
            switch (field)
            {
                case AccessibilityField.Language:
                    workingData.language = persistedData.language;
                    break;
                case AccessibilityField.SubtitlesEnabled:
                    workingData.subtitlesEnabled = persistedData.subtitlesEnabled;
                    break;
                case AccessibilityField.SubtitleSize:
                    workingData.subtitleSize = persistedData.subtitleSize;
                    break;
                case AccessibilityField.SubtitleBackgroundEnabled:
                    workingData.subtitleBackgroundEnabled = persistedData.subtitleBackgroundEnabled;
                    break;
                case AccessibilityField.ColorblindMode:
                    workingData.colorblindMode = persistedData.colorblindMode;
                    break;
            }
        }

        _modifiedFieldsSet.Clear();
        RefreshModifiedFieldsArray();

        SyncUIToData(workingData);
        ApplySettingsToGame(workingData);
    }

    /// <summary>
    /// Remet les valeurs par défaut du jeu (et les persiste immédiatement dans PlayerPrefs).
    /// </summary>
    public void RestoreDefaults()
    {
        AccessibilitySettingsData defaults = AccessibilitySettingsData.CreateDefault();

        workingData = defaults.Clone();
        persistedData = defaults.Clone();

        SaveToPlayerPrefs(persistedData);
        PlayerPrefs.Save();

        _modifiedFieldsSet.Clear();
        RefreshModifiedFieldsArray();

        SyncUIToData(workingData);
        ApplySettingsToGame(workingData);
    }

    private void RegisterCallbacks()
    {
        if (_view.LanguageDropdown != null)
        {
            _view.LanguageDropdown.RegisterValueChangedCallback(evt =>
            {
                if (_isSyncingUI) return;
                if (Enum.TryParse(evt.newValue, out GameLanguage parsed))
                {
                    workingData.language = parsed;
                    TrackFieldModification(
                        AccessibilityField.Language,
                        !EqualityComparer<GameLanguage>.Default.Equals(workingData.language, persistedData.language)
                    );
                    ApplySettingsToGame(workingData);
                }
            });
        }

        if (_view.SubtitlesToggle != null)
        {
            _view.SubtitlesToggle.RegisterValueChangedCallback(evt =>
            {
                if (_isSyncingUI) return;
                workingData.subtitlesEnabled = evt.newValue;
                TrackFieldModification(
                    AccessibilityField.SubtitlesEnabled,
                    workingData.subtitlesEnabled != persistedData.subtitlesEnabled
                );
                UpdateDependentControlsState(workingData.subtitlesEnabled);
                ApplySettingsToGame(workingData);
            });
        }

        if (_view.SubtitleSizeDropdown != null)
        {
            _view.SubtitleSizeDropdown.RegisterValueChangedCallback(evt =>
            {
                if (_isSyncingUI) return;
                if (Enum.TryParse(evt.newValue, out SubtitleSize parsed))
                {
                    workingData.subtitleSize = parsed;
                    TrackFieldModification(
                        AccessibilityField.SubtitleSize,
                        !EqualityComparer<SubtitleSize>.Default.Equals(workingData.subtitleSize, persistedData.subtitleSize)
                    );
                    ApplySettingsToGame(workingData);
                }
            });
        }

        if (_view.SubtitleBgToggle != null)
        {
            _view.SubtitleBgToggle.RegisterValueChangedCallback(evt =>
            {
                if (_isSyncingUI) return;
                workingData.subtitleBackgroundEnabled = evt.newValue;
                TrackFieldModification(
                    AccessibilityField.SubtitleBackgroundEnabled,
                    workingData.subtitleBackgroundEnabled != persistedData.subtitleBackgroundEnabled
                );
                ApplySettingsToGame(workingData);
            });
        }

        if (_view.ColorblindDropdown != null)
        {
            _view.ColorblindDropdown.RegisterValueChangedCallback(evt =>
            {
                if (_isSyncingUI) return;
                if (Enum.TryParse(evt.newValue, out ColorblindMode parsed))
                {
                    workingData.colorblindMode = parsed;
                    TrackFieldModification(
                        AccessibilityField.ColorblindMode,
                        !EqualityComparer<ColorblindMode>.Default.Equals(workingData.colorblindMode, persistedData.colorblindMode)
                    );
                    ApplySettingsToGame(workingData);
                }
            });
        }
    }

    private void TrackFieldModification(AccessibilityField field, bool isDifferentFromPersisted)
    {
        if (isDifferentFromPersisted)
            _modifiedFieldsSet.Add(field);
        else
            _modifiedFieldsSet.Remove(field);

        RefreshModifiedFieldsArray();
    }

    private void RefreshModifiedFieldsArray()
    {
        _modifiedFieldsArray = _modifiedFieldsSet.ToArray();
    }

    private void SyncUIToData(AccessibilitySettingsData source)
    {
        _isSyncingUI = true;
        try
        {
            if (_view.LanguageDropdown != null)
                _view.LanguageDropdown.value = source.language.ToString();

            if (_view.SubtitlesToggle != null)
                _view.SubtitlesToggle.value = source.subtitlesEnabled;

            if (_view.SubtitleSizeDropdown != null)
                _view.SubtitleSizeDropdown.value = source.subtitleSize.ToString();

            if (_view.SubtitleBgToggle != null)
                _view.SubtitleBgToggle.value = source.subtitleBackgroundEnabled;

            if (_view.ColorblindDropdown != null)
                _view.ColorblindDropdown.value = source.colorblindMode.ToString();

            UpdateDependentControlsState(source.subtitlesEnabled);
        }
        finally
        {
            _isSyncingUI = false;
        }
    }

    private void UpdateDependentControlsState(bool subtitlesEnabled)
    {
        _view.SubtitleSizeDropdown?.SetEnabled(subtitlesEnabled);
        _view.SubtitleBgToggle?.SetEnabled(subtitlesEnabled);
    }

    private void SaveToPlayerPrefs(AccessibilitySettingsData dataToSave)
    {
        string json = JsonUtility.ToJson(dataToSave);
        PlayerPrefs.SetString(PlayerPrefsKey, json);
    }

    private void ApplySettingsToGame(AccessibilitySettingsData settings)
    {
        // Brancher ici la localisation, l'affichage des sous-titres et le shader/profil daltonien
    }
}
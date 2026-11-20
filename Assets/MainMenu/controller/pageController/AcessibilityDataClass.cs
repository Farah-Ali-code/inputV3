using System;
using UnityEngine;

public enum AccessibilityField
{
    Language,
    SubtitlesEnabled,
    SubtitleSize,
    SubtitleBackgroundEnabled,
    ColorblindMode
}

public enum SubtitleSize
{
    Small,
    Medium,
    Large
}

public enum ColorblindMode
{
    None,
    Protanopia,
    Deuteranopia,
    Tritanopia
}

public enum GameLanguage
{
    French,
    English,
    Spanish,
    German
}

[Serializable]
public class AccessibilitySettingsData
{
    private const string LanguageKey = "Accessibility_Language";
    private const string SubtitlesEnabledKey = "Accessibility_SubtitlesEnabled";
    private const string SubtitleSizeKey = "Accessibility_SubtitleSize";
    private const string SubtitleBackgroundEnabledKey = "Accessibility_SubtitleBackgroundEnabled";
    private const string ColorblindModeKey = "Accessibility_ColorblindMode";

    public static AccessibilitySettingsData Current { get; private set; }

    private AccessibilitySettingsData persistedData;

    public GameLanguage language;
    public bool subtitlesEnabled;
    public SubtitleSize subtitleSize;
    public bool subtitleBackgroundEnabled;
    public ColorblindMode colorblindMode;

    public AccessibilitySettingsData()
    {
        Current = this;

        if (HasSavedData())
        {
            persistedData = LoadFromPlayerPrefs();
            CopyFrom(persistedData);
        }
        else
        {
            persistedData = CreateDefault();
            CopyFrom(persistedData);
        }
    }

    /// <summary>
    /// Valeurs d'usine / par défaut du jeu (utilisées à la toute première ouverture
    /// et lors d'un "Restore to Default").
    /// </summary>
    public static AccessibilitySettingsData CreateDefault()
    {
        return new AccessibilitySettingsData
        {
            language = GameLanguage.French,
            subtitlesEnabled = true,
            subtitleSize = SubtitleSize.Medium,
            subtitleBackgroundEnabled = true,
            colorblindMode = ColorblindMode.None
        };
    }

    public AccessibilitySettingsData Clone()
    {
        return new AccessibilitySettingsData
        {
            language = language,
            subtitlesEnabled = subtitlesEnabled,
            subtitleSize = subtitleSize,
            subtitleBackgroundEnabled = subtitleBackgroundEnabled,
            colorblindMode = colorblindMode
        };
    }

    /// <summary>
    /// Enregistre l'état courant dans persistedData et sur le disque via PlayerPrefs.
    /// </summary>
    public static void PersistData()
    {
        if (Current == null) return;

        Current.persistedData = Current.Clone();
        SaveToPlayerPrefs(Current.persistedData);
    }

    /// <summary>
    /// Annule les modifications non sauvegardées en revenant aux dernières données persistées.
    /// </summary>
    public static void RollBackData()
    {
        if (Current == null || Current.persistedData == null) return;

        Current.CopyFrom(Current.persistedData);
    }

    /// <summary>
    /// Réinitialise les valeurs courantes vers les valeurs par défaut (sans forcément écraser la sauvegarde tant que PersistData n'est pas appelé).
    /// </summary>
    public static void ResetDataToDefault()
    {
        if (Current == null) return;

        AccessibilitySettingsData defaults = CreateDefault();
        Current.CopyFrom(defaults);
    }

    private void CopyFrom(AccessibilitySettingsData source)
    {
        if (source == null) return;

        language = source.language;
        subtitlesEnabled = source.subtitlesEnabled;
        subtitleSize = source.subtitleSize;
        subtitleBackgroundEnabled = source.subtitleBackgroundEnabled;
        colorblindMode = source.colorblindMode;
    }

    private static bool HasSavedData()
    {
        return PlayerPrefs.HasKey(LanguageKey)
            && PlayerPrefs.HasKey(SubtitlesEnabledKey)
            && PlayerPrefs.HasKey(SubtitleSizeKey)
            && PlayerPrefs.HasKey(SubtitleBackgroundEnabledKey)
            && PlayerPrefs.HasKey(ColorblindModeKey);
    }

    private static AccessibilitySettingsData LoadFromPlayerPrefs()
    {
        AccessibilitySettingsData defaults = CreateDefault();

        return new AccessibilitySettingsData
        {
            language = (GameLanguage)PlayerPrefs.GetInt(LanguageKey, (int)defaults.language),
            subtitlesEnabled = PlayerPrefs.GetInt(SubtitlesEnabledKey, defaults.subtitlesEnabled ? 1 : 0) == 1,
            subtitleSize = (SubtitleSize)PlayerPrefs.GetInt(SubtitleSizeKey, (int)defaults.subtitleSize),
            subtitleBackgroundEnabled = PlayerPrefs.GetInt(SubtitleBackgroundEnabledKey, defaults.subtitleBackgroundEnabled ? 1 : 0) == 1,
            colorblindMode = (ColorblindMode)PlayerPrefs.GetInt(ColorblindModeKey, (int)defaults.colorblindMode)
        };
    }

    private static void SaveToPlayerPrefs(AccessibilitySettingsData data)
    {
        PlayerPrefs.SetInt(LanguageKey, (int)data.language);
        PlayerPrefs.SetInt(SubtitlesEnabledKey, data.subtitlesEnabled ? 1 : 0);
        PlayerPrefs.SetInt(SubtitleSizeKey, (int)data.subtitleSize);
        PlayerPrefs.SetInt(SubtitleBackgroundEnabledKey, data.subtitleBackgroundEnabled ? 1 : 0);
        PlayerPrefs.SetInt(ColorblindModeKey, (int)data.colorblindMode);
        PlayerPrefs.Save();
    }
}
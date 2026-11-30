using System;
using System.IO;
using UnityEngine;

// The local player's own look preferences, saved to settings.json on their machine.
// A settings menu only needs to set LookSettings.Sensitivity, then call Save() when it closes.
public static class LookSettings
{
    public const float MinSensitivity = 0.1f;
    public const float MaxSensitivity = 5f;
    public const float DefaultSensitivity = 1f;

    [Serializable]
    private class Data
    {
        public float sensitivity = DefaultSensitivity;
    }

    private static Data data;
    private static bool hasUnsavedChanges;

    public static string FilePath => Path.Combine(Application.persistentDataPath, "settings.json");

    // Multiplier applied on top of PlayerCam's sensX/sensY
    public static float Sensitivity
    {
        get
        {
            EnsureLoaded();
            return data.sensitivity;
        }
        set
        {
            EnsureLoaded();
            float clamped = Mathf.Clamp(value, MinSensitivity, MaxSensitivity);
            if (Mathf.Approximately(clamped, data.sensitivity))
                return;

            data.sensitivity = clamped;
            hasUnsavedChanges = true;
        }
    }

    // Also runs automatically on quit, but a crash would lose anything not saved before then
    public static void Save()
    {
        if (!hasUnsavedChanges)
            return;

        hasUnsavedChanges = !TryWrite();
    }

    private static void EnsureLoaded()
    {
        if (data != null)
            return;

        data = new Data();
        Application.quitting += Save;

        // First run: create the file so it exists to be found and edited
        if (!File.Exists(FilePath))
        {
            TryWrite();
            return;
        }

        try
        {
            // Overwrite keeps the default for any field missing from the file
            JsonUtility.FromJsonOverwrite(File.ReadAllText(FilePath), data);
            // The file can be hand-edited, so don't trust its range
            data.sensitivity = Mathf.Clamp(data.sensitivity, MinSensitivity, MaxSensitivity);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[LookSettings] Could not read {FilePath}, using defaults: {e.Message}");
            data = new Data();
        }
    }

    private static bool TryWrite()
    {
        try
        {
            File.WriteAllText(FilePath, JsonUtility.ToJson(data, true));
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[LookSettings] Could not save {FilePath}: {e.Message}");
            return false;
        }
    }
}

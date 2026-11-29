using System;
using System.IO;
using UnityEngine;

// What is saved: where the player is and how far they got.
[Serializable]
public class SaveData
{
    public string scene;
    public int level;
    public string checkpointId;
}

// One JSON file in the persistent data folder, written at checkpoints and level changes.
public static class SaveSystem
{
    static string FilePath => Path.Combine(Application.persistentDataPath, "save.json");

    public static bool HasSave => File.Exists(FilePath);

    public static void Save(SaveData data)
    {
        File.WriteAllText(FilePath, JsonUtility.ToJson(data, true));
    }

    public static bool TryLoad(out SaveData data)
    {
        data = null;
        if (!HasSave) return false;
        try
        {
            data = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
            return data != null && !string.IsNullOrEmpty(data.scene);
        }
        catch (Exception e)
        {
            Debug.LogWarning("Save file unreadable, ignored: " + e.Message);
            return false;
        }
    }

    public static void Delete()
    {
        if (HasSave) File.Delete(FilePath);
    }
}
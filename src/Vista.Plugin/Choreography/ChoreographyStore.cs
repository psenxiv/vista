#if DEBUG
using Vista.Core.Choreography;
using Vista.Core.Scenes;

namespace Vista.Plugin.Choreography;

/// <summary>Keeps the listed rows in a file of their own in the plugin's config folder, written a moment after they change.</summary>
internal sealed class ChoreographyStore(ActorRows rows)
{
    private const string FileName = "choreography.json";

    /// <summary>How long, in milliseconds, after a change the file is written.</summary>
    private const long WriteAfter = 500;

    private long? changed;
    private bool failed;

    // False until what's there has been read or set aside, so that it's never written over unseen.
    private bool readable;

    private static string Folder => Plugin.PluginInterface.ConfigDirectory.FullName;

    private static string FilePath => Path.Combine(Folder, FileName);

    /// <summary>Notes that the rows may have changed.</summary>
    public void Changed() => changed = Environment.TickCount64;

    /// <summary>Writes the file once the rows have been left alone for a moment. Call each framework update.</summary>
    public void Tick()
    {
        if (changed is { } at && Environment.TickCount64 - at >= WriteAfter)
            Save();
    }

    /// <summary>Writes the file now if the rows have changed since it last was; a file that can't be written is only logged.</summary>
    public void Save()
    {
        if (changed is null || !readable)
            return;
        changed = null;
        try
        {
            Directory.CreateDirectory(Folder);
            SceneFolder.Write(FilePath, ChoreographyJson.Write(rows.Snapshot().Actors));
            failed = false;
        }
        catch (Exception ex) when (SceneFolder.IsFileError(ex))
        {
            changed = Environment.TickCount64;
            if (!failed)
                Plugin.Log.Warning(ex, "[actors] the choreography couldn't be saved");
            failed = true;
        }
    }

    /// <summary>The rows in the file, or none when there isn't one or it can't be read; one that isn't well formed is set aside.</summary>
    public IReadOnlyList<ActorEntry> Load()
    {
        try
        {
            IReadOnlyList<ActorEntry> found = File.Exists(FilePath)
                ? ChoreographyJson.Read(File.ReadAllText(FilePath))
                : [];
            readable = true;
            return found;
        }
        catch (InvalidDataException ex)
        {
            Plugin.Log.Warning(ex, "[actors] the choreography file couldn't be read, so it was set aside");
            readable = SetAside();
        }
        catch (Exception ex) when (SceneFolder.IsFileError(ex))
        {
            Plugin.Log.Warning(ex, "[actors] the choreography file couldn't be opened");
        }

        return [];
    }

    /// <summary>Renames the file that's there; true when it's out of the way.</summary>
    private static bool SetAside()
    {
        try
        {
            File.Move(FilePath, Path.ChangeExtension(FilePath, ".bad.json"), overwrite: true);
            return true;
        }
        catch (Exception ex) when (SceneFolder.IsFileError(ex))
        {
            Plugin.Log.Warning(ex, "[actors] the choreography file couldn't be set aside");
            return false;
        }
    }
}
#endif

#if DEBUG
using Vista.Core.Choreography;

namespace Vista.Plugin.Choreography;

/// <summary>Keeps the listed rows in a file of their own in the plugin's config folder, written a moment after they change.</summary>
internal sealed class ChoreographyStore(ActorRows rows)
{
    private const string FileName = "choreography.json";

    /// <summary>How long, in milliseconds, after a change the file is written.</summary>
    private const long WriteAfter = 500;

    private long? changed;
    private bool failed;

    private static string Folder => Plugin.PluginInterface.ConfigDirectory.FullName;

    private static string Path => System.IO.Path.Combine(Folder, FileName);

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
        if (changed is null)
            return;
        changed = null;
        try
        {
            Directory.CreateDirectory(Folder);
            var partial = Path + ".tmp";
            File.WriteAllText(partial, ChoreographyJson.Write(rows.Snapshot().Actors));
            File.Move(partial, Path, overwrite: true);
            failed = false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (!failed)
                Plugin.Log.Warning(ex, "[actors] the choreography couldn't be saved");
            failed = true;
        }
    }

    /// <summary>The rows in the file, or none when there isn't one or it can't be read; one that isn't well formed is set aside.</summary>
    public static IReadOnlyList<ActorEntry> Load()
    {
        try
        {
            return File.Exists(Path) ? ChoreographyJson.Read(File.ReadAllText(Path)) : [];
        }
        catch (InvalidDataException ex)
        {
            Plugin.Log.Warning(ex, "[actors] the choreography file couldn't be read, so it was set aside");
            SetAside();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Plugin.Log.Warning(ex, "[actors] the choreography file couldn't be opened");
        }

        return [];
    }

    private static void SetAside()
    {
        try
        {
            File.Move(Path, System.IO.Path.ChangeExtension(Path, ".bad.json"), overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Plugin.Log.Warning(ex, "[actors] the choreography file couldn't be set aside");
        }
    }
}
#endif

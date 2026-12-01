using Dalamud.Game;
using Dalamud.Plugin.Services;
using Lumina;
using Lumina.Data;
using Lumina.Excel;

namespace Storybook.Fakes;

/// <summary>The game's own sheets and files, read from where it's installed.</summary>
internal sealed class FakeData : IDataManager
{
    private const string FolderVariable = "FFXIV_SQPACK";

    private static readonly Lazy<GameData> Installed = new(() =>
        new GameData(
            Environment.GetEnvironmentVariable(FolderVariable)!,
            new LuminaOptions { PanicOnSheetChecksumMismatch = false }
        )
    );

    public ClientLanguage Language => ClientLanguage.English;

    public GameData GameData => Installed.Value;

    public ExcelModule Excel => GameData.Excel;

    public bool HasModifiedGameDataFiles => false;

    public ExcelSheet<T> GetExcelSheet<T>(ClientLanguage? language = null, string? name = null)
        where T : struct, IExcelRow<T> => GameData.GetExcelSheet<T>()!;

    public SubrowExcelSheet<T> GetSubrowExcelSheet<T>(ClientLanguage? language = null, string? name = null)
        where T : struct, IExcelSubrow<T> => GameData.GetSubrowExcelSheet<T>()!;

    public FileResource? GetFile(string path) => GameData.GetFile(path);

    public T? GetFile<T>(string path)
        where T : FileResource => GameData.GetFile<T>(path);

    public Task<T> GetFileAsync<T>(string path, CancellationToken cancellationToken)
        where T : FileResource => Task.FromResult(GameData.GetFile<T>(path)!);

    public bool FileExists(string path) => GameData.FileExists(path);
}

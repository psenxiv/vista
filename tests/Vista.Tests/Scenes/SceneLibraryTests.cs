using Vista.Core.Scenes;
using Vista.Core.Session;
using Xunit;
using static Vista.Tests.Fixtures;
using static Vista.Tests.Scenes.SceneFixtures;

namespace Vista.Tests.Scenes;

public sealed class SceneLibraryTests : IDisposable
{
    private readonly TempFolder temp = new();
    private readonly TempFolder other = new();
    private readonly SessionState state = new();
    private readonly SceneLibrary library;
    private readonly SceneLibrary next;

    public SceneLibraryTests()
    {
        state.Edit();
        library = new SceneLibrary(
            temp.Folder,
            () => state.Scene,
            state.LoadScene,
            () => state.LoadRefusal,
            new UnreadableNotices()
        );
        next = new SceneLibrary(
            other.Folder,
            () => state.Scene,
            state.LoadScene,
            () => state.LoadRefusal,
            new UnreadableNotices()
        );
    }

    public void Dispose()
    {
        temp.Dispose();
        other.Dispose();
    }

    /// <summary>Moves to <paramref name="to"/>, whose folder needs nothing done to it first.</summary>
    private (bool Moved, string? Refusal) MoveTo(SceneLibrary to) => library.MoveTo(to, () => null);

    private string EditedTrackName => state.Scene.Tracks[0].Name;

    private void RenameFirstTrack(string name) => Assert.Null(state.RenameTrack(state.Scene.Tracks[0].Id, name));

    private void Save(string scene, string trackName) => temp.Folder.SaveScene(scene, Named(trackName));

    [Fact]
    public void OpeningAnEmptyFolderMakesScene1()
    {
        Assert.Null(library.Open("Gone"));

        Assert.Equal("Scene 1", library.CurrentName);
        Assert.Equal(["Scene 1.json"], temp.SceneFiles());
        Assert.Equal("Track 1", Assert.Single(state.Scene.Tracks).Name);
        Assert.Equal("Track 1", FirstTrackIn(temp, "Scene 1"));
    }

    [Fact]
    public void OpeningNeverOverwritesAnUnreadableFile()
    {
        File.WriteAllText(Path.Combine(temp.Scenes, "Scene 1.json"), "{");

        Assert.Null(library.Open(null));

        // Scene 1 is taken by the unreadable file, so the next free name is Scene 2.
        Assert.Equal("Scene 2", library.CurrentName);
        Assert.Equal("{", File.ReadAllText(Path.Combine(temp.Scenes, "Scene 1.json")));
    }

    [Fact]
    public void OpeningPicksTheLastSceneIgnoringCase()
    {
        Save("Dawn", "Crane");
        Save("Dusk", "Dolly");

        Assert.Null(library.Open("dusk"));

        Assert.Equal("Dusk", library.CurrentName);
        Assert.Equal("Dolly", EditedTrackName);
    }

    [Fact]
    public void OpeningFallsBackToTheFirstSceneByName()
    {
        Save("dusk", "Dolly");
        Save("Dawn", "Crane");

        Assert.Null(library.Open("Gone"));

        Assert.Equal("Dawn", library.CurrentName);
        Assert.Equal("Crane", EditedTrackName);
    }

    [Fact]
    public void OpeningByItselfSkipsScenesFromANewerVista()
    {
        // Aurora is the last scene and first by name, but a newer Vista saved it.
        File.WriteAllText(Path.Combine(temp.Scenes, "Aurora.json"), "{ \"format\": 4 }");
        Save("Dawn", "Crane");

        Assert.Null(library.Open("Aurora"));

        Assert.Equal("Dawn", library.CurrentName);
        Assert.Equal("Crane", EditedTrackName);
    }

    [Fact]
    public void OpeningWhenTheLastSceneCantBeReadSaysWhichSceneOpenedInstead()
    {
        File.WriteAllText(temp.ScenePath("Broken"), "{");
        Save("Dawn", "Crane");

        Assert.Null(library.Open("Broken"));

        Assert.Equal("Dawn", library.CurrentName);
        Assert.Equal("Could not read Broken, so Dawn is open instead. The file may be damaged.", library.Notice);
    }

    [Fact]
    public void TheNoticeNamesTheFileAsItIsSpelledOnDisk()
    {
        File.WriteAllText(temp.ScenePath("Broken"), "{");
        Save("Dawn", "Crane");

        library.Open("broken");

        Assert.Equal("Could not read Broken, so Dawn is open instead. The file may be damaged.", library.Notice);
    }

    [Fact]
    public void TheNoticeNamesTheNewSceneWhenNothingElseCanBeRead()
    {
        File.WriteAllText(temp.ScenePath("Broken"), "{");

        Assert.Null(library.Open("Broken"));

        // No scene is readable, so Open makes the first free "Scene N", which is Scene 1.
        Assert.Equal("Could not read Broken, so Scene 1 is open instead. The file may be damaged.", library.Notice);
    }

    [Fact]
    public void OpeningTheLastSceneGivesNoNotice()
    {
        File.WriteAllText(temp.ScenePath("Broken"), "{");
        Save("Dawn", "Crane");

        library.Open("Dawn");

        Assert.Null(library.Notice);
    }

    [Fact]
    public void OpeningWithNoLastSceneGivesNoNoticeEvenWithAnUnreadableFile()
    {
        File.WriteAllText(temp.ScenePath("Broken"), "{");
        Save("Dawn", "Crane");

        library.Open(null);

        Assert.Null(library.Notice);
    }

    [Fact]
    public void OpeningWhenTheLastSceneIsGoneGivesNoNotice()
    {
        Save("Dawn", "Crane");

        library.Open("Gone");

        Assert.Null(library.Notice);
    }

    [Fact]
    public void OpeningWhenTheLastSceneIsFromANewerVistaGivesNoNotice()
    {
        File.WriteAllText(temp.ScenePath("Future"), "{ \"format\": 4 }");
        Save("Dawn", "Crane");

        library.Open("Future");

        Assert.Equal("Dawn", library.CurrentName);
        Assert.Null(library.Notice);
    }

    [Fact]
    public void TheNoticeGoesWithTheNextOpen()
    {
        File.WriteAllText(temp.ScenePath("Broken"), "{");
        Save("Dawn", "Crane");
        library.Open("Broken");

        library.Open("Dawn");

        Assert.Null(library.Notice);
    }

    [Fact]
    public void TheStartupNoticeCountsAsTellingThePlayerAboutThatFile()
    {
        var notices = new UnreadableNotices();
        var told = new SceneLibrary(temp.Folder, () => state.Scene, state.LoadScene, () => state.LoadRefusal, notices);
        File.WriteAllText(temp.ScenePath("Broken"), "{");
        Save("Dawn", "Crane");

        told.Open("Broken");

        Assert.Null(notices.Unlisted("Broken"));
    }

    [Fact]
    public void OpeningASceneFromANewerVistaAsksForANewerVista()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        File.WriteAllText(Path.Combine(temp.Scenes, "Future.json"), "{ \"format\": 4 }");

        Assert.Equal(
            "Could not open Future: This scene needs a newer version of Vista. Update Vista to open it.",
            library.Switch("Future")
        );
        Assert.Equal("Dawn", library.CurrentName);
    }

    [Fact]
    public void AnOlderSceneOpenedWithoutABackupIsOnlySavedOnceItsBackupIsWritten()
    {
        temp.WriteFormatOne("Harbour");
        temp.BlockBackups();
        Assert.Null(library.Open("Harbour"));
        RenameFirstTrack("Jib");

        Assert.StartsWith("Could not save Harbour:", library.SaveNow());

        File.Delete(temp.Folder.BackupsDir);
        Assert.Null(library.SaveNow());
        Assert.Equal("Jib", FirstTrackIn(temp, "Harbour"));
        var backup = Assert.Single(Directory.GetFiles(temp.Folder.BackupsDir, "*", SearchOption.AllDirectories));
        Assert.Equal(FormatOneSceneJson(), File.ReadAllText(backup));
    }

    [Fact]
    public void SwitchingSavesTheOpenSceneThenLoads()
    {
        Save("Dawn", "Crane");
        Save("Dusk", "Dolly");
        library.Open("Dawn");
        RenameFirstTrack("Jib");

        Assert.Null(library.Switch("Dusk"));

        Assert.Equal("Jib", FirstTrackIn(temp, "Dawn"));
        Assert.Equal("Dusk", library.CurrentName);
        Assert.Equal("Dolly", EditedTrackName);
    }

    [Fact]
    public void SwitchingToTheOpenSceneKeepsUndo()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        RenameFirstTrack("Jib");

        Assert.Null(library.Switch("Dawn"));

        Assert.Equal("Dawn", library.CurrentName);
        Assert.Equal("Jib", EditedTrackName);
        Assert.True(state.CanUndo);
        // Neither saved nor reloaded: the file on disk still has the name from before the rename.
        Assert.Equal("Crane", FirstTrackIn(temp, "Dawn"));
    }

    [Fact]
    public void SwitchingToTheOpenSceneInAnotherCaseKeepsUndo()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        RenameFirstTrack("Jib");

        Assert.Null(library.Switch("DAWN"));

        Assert.Equal("Dawn", library.CurrentName);
        Assert.Equal("Jib", EditedTrackName);
        Assert.True(state.CanUndo);
        Assert.Equal("Crane", FirstTrackIn(temp, "Dawn"));
    }

    [Fact]
    public void SwitchingIsRefusedWhenTheSaveFails()
    {
        Save("Dawn", "Crane");
        Save("Dusk", "Dolly");
        library.Open("Dawn");
        RenameFirstTrack("Jib");
        Directory.Delete(temp.Scenes, recursive: true);

        Assert.StartsWith("Could not save Dawn:", library.Switch("Dusk"));

        Assert.Equal("Dawn", library.CurrentName);
        Assert.Equal("Jib", EditedTrackName);
    }

    [Fact]
    public void SwitchingToAnUnreadableSceneIsRefused()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        File.WriteAllText(Path.Combine(temp.Scenes, "Dusk.json"), "{");

        Assert.StartsWith("Could not open Dusk:", library.Switch("Dusk"));

        Assert.Equal("Dawn", library.CurrentName);
        Assert.Equal("Crane", EditedTrackName);
    }

    [Fact]
    public void ARefusedLoadIsPassedThrough()
    {
        Save("Dawn", "Crane");
        Save("Dusk", "Dolly");
        library.Open("Dawn");
        LiveTwoPoints(state);
        Assert.Equal(CameraMode.Live, state.Mode);

        Assert.Equal("A scene can't be loaded while Live.", library.Switch("Dusk"));

        Assert.Equal("Dawn", library.CurrentName);
        Assert.Equal("Crane", EditedTrackName);
    }

    [Theory]
    [InlineData("  ", "Enter a name.")]
    [InlineData("a/b", "That name can't be used as a file name.")]
    [InlineData("dusk", "A scene with that name exists.")]
    [InlineData(" Broken ", "A scene with that name exists.")]
    public void NewAndDuplicateRefuseBadNames(string name, string refusal)
    {
        Save("Dawn", "Crane");
        Save("Dusk", "Dolly");
        File.WriteAllText(Path.Combine(temp.Scenes, "Broken.json"), "{");
        library.Open("Dawn");

        Assert.Equal(refusal, library.New(name));
        Assert.Equal(refusal, library.Duplicate(name));

        Assert.Equal("Dawn", library.CurrentName);
        Assert.Equal(["Broken.json", "Dawn.json", "Dusk.json"], temp.SceneFiles());
    }

    [Fact]
    public void NewSavesTheOpenSceneAndOpensAnEmptyOne()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        RenameFirstTrack("Jib");

        Assert.Null(library.New("  Night  "));

        Assert.Equal("Night", library.CurrentName);
        Assert.Equal(["Dawn.json", "Night.json"], temp.SceneFiles());
        Assert.Equal("Jib", FirstTrackIn(temp, "Dawn"));
        Assert.Equal("Track 1", FirstTrackIn(temp, "Night"));
        Assert.Equal("Track 1", Assert.Single(state.Scene.Tracks).Name);
    }

    [Fact]
    public void NewIsRefusedWhenTheSaveFails()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        RenameFirstTrack("Jib");
        Directory.Delete(temp.Scenes, recursive: true);

        Assert.StartsWith("Could not save Dawn:", library.New("Night"));

        Assert.Equal("Dawn", library.CurrentName);
        Assert.Equal("Jib", EditedTrackName);
    }

    [Fact]
    public void RenamingMovesTheFileAndKeepsUndo()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        RenameFirstTrack("Jib");

        Assert.Null(library.Rename(" Dusk "));

        Assert.Equal("Dusk", library.CurrentName);
        Assert.Equal(["Dusk.json"], temp.SceneFiles());
        Assert.True(state.CanUndo);

        library.SaveNow();
        Assert.Equal("Jib", FirstTrackIn(temp, "Dusk"));
        Assert.Equal(["Dusk.json"], temp.SceneFiles());
    }

    [Fact]
    public void RenamingToTheSameNameInAnotherCaseIsAllowed()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");

        Assert.Null(library.Rename("DAWN"));
        Assert.Equal("DAWN", library.CurrentName);
        Assert.Equal(["DAWN.json"], temp.SceneFiles());

        Assert.Null(library.Rename("DAWN"));
        Assert.Equal(["DAWN.json"], temp.SceneFiles());
    }

    [Theory]
    [InlineData("dusk", "A scene with that name exists.")]
    [InlineData("Dawn.", "That name can't be used as a file name.")]
    public void RenamingRefusesBadNames(string name, string refusal)
    {
        Save("Dawn", "Crane");
        Save("Dusk", "Dolly");
        library.Open("Dawn");

        Assert.Equal(refusal, library.Rename(name));

        Assert.Equal("Dawn", library.CurrentName);
        Assert.Equal(["Dawn.json", "Dusk.json"], temp.SceneFiles());
    }

    [Fact]
    public void RenamingAnotherSceneRenamesItsFileAndLeavesTheOpenSceneAlone()
    {
        Save("Dawn", "Crane");
        Save("Dusk", "Dolly");
        library.Open("Dawn");
        RenameFirstTrack("Jib");

        Assert.Null(library.Rename("Dusk", "Night"));

        Assert.Equal("Dawn", library.CurrentName);
        Assert.Equal("Jib", EditedTrackName);
        Assert.Equal(["Dawn.json", "Night.json"], temp.SceneFiles());
        Assert.Equal("Dolly", FirstTrackIn(temp, "Night"));
    }

    [Fact]
    public void RenamingAnotherSceneRefusesATakenName()
    {
        Save("Dawn", "Crane");
        Save("Dusk", "Dolly");
        library.Open("Dawn");

        Assert.Equal("A scene with that name exists.", library.Rename("Dusk", "Dawn"));

        Assert.Equal(["Dawn.json", "Dusk.json"], temp.SceneFiles());
    }

    [Fact]
    public void RenamingAnotherSceneRefusesABadName()
    {
        Save("Dawn", "Crane");
        Save("Dusk", "Dolly");
        library.Open("Dawn");

        Assert.Equal("That name can't be used as a file name.", library.Rename("Dusk", "a/b"));

        Assert.Equal(["Dawn.json", "Dusk.json"], temp.SceneFiles());
    }

    [Fact]
    public void DuplicatingAnotherSceneCopiesItsFileWithoutOpeningItOrTouchingTheOpenScene()
    {
        Save("Dawn", "Crane");
        Save("Dusk", "Dolly");
        library.Open("Dawn");
        RenameFirstTrack("Jib");

        Assert.Null(library.Duplicate("Dusk", "Dusk copy"));

        Assert.Equal("Dawn", library.CurrentName);
        Assert.Equal("Jib", EditedTrackName);
        Assert.Equal("Dolly", FirstTrackIn(temp, "Dusk copy"));
        // The open scene's own file is untouched: it was saved with "Crane" and never re-saved.
        Assert.Equal("Crane", FirstTrackIn(temp, "Dawn"));
        // The open scene was never reloaded, so its undo history (the rename above) still stands.
        Assert.True(state.CanUndo);
    }

    [Fact]
    public void DuplicatingAnUnreadableSceneIsRefusedAndWritesNoCopy()
    {
        Save("Dawn", "Crane");
        File.WriteAllText(Path.Combine(temp.Scenes, "Broken.json"), "{");
        library.Open("Dawn");

        var refusal = library.Duplicate("Broken", "Broken copy");

        Assert.StartsWith("Could not open Broken: ", refusal, StringComparison.Ordinal);
        Assert.Equal("Dawn", library.CurrentName);
        Assert.Equal(["Broken.json", "Dawn.json"], temp.SceneFiles());
    }

    [Fact]
    public void DuplicatingAnotherSceneRefusesATakenName()
    {
        Save("Dawn", "Crane");
        Save("Dusk", "Dolly");
        library.Open("Dawn");

        Assert.Equal("A scene with that name exists.", library.Duplicate("Dusk", "Dawn"));
    }

    [Fact]
    public void DeletingAnotherSceneDeletesOnlyItsFile()
    {
        Save("Dawn", "Crane");
        Save("Dusk", "Dolly");
        library.Open("Dawn");

        Assert.Null(library.Delete("Dusk"));

        Assert.Equal("Dawn", library.CurrentName);
        Assert.Equal(["Dawn.json"], temp.SceneFiles());
    }

    [Fact]
    public void DeletingAnotherSceneIsRefusedWhenTheFolderHasGone()
    {
        Save("Dawn", "Crane");
        Save("Dusk", "Dolly");
        library.Open("Dawn");
        Directory.Delete(temp.Scenes, recursive: true);

        Assert.StartsWith("Could not delete Dusk:", library.Delete("Dusk"));

        Assert.Equal("Dawn", library.CurrentName);
    }

    [Fact]
    public void DuplicatingSavesACopyAndOpensIt()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        RenameFirstTrack("Jib");
        Assert.Null(state.SetUseSwitchboard(true));

        Assert.Null(library.Duplicate("Dawn copy"));

        Assert.Equal("Dawn copy", library.CurrentName);
        Assert.Equal("Jib", FirstTrackIn(temp, "Dawn"));
        Assert.Equal("Jib", FirstTrackIn(temp, "Dawn copy"));
        Assert.Equal("Jib", EditedTrackName);
        Assert.True(temp.Folder.LoadScene("Dawn copy").Switchboard.Enabled);
        Assert.True(state.Scene.Switchboard.Enabled);
        Assert.False(state.CanUndo);
    }

    [Fact]
    public void DeletingOpensTheFirstRemainingSceneThenMakesScene1()
    {
        Save("Dawn", "Crane");
        Save("Dusk", "Dolly");
        library.Open("Dusk");

        Assert.Null(library.Delete());
        Assert.Equal("Dawn", library.CurrentName);
        Assert.Equal("Crane", EditedTrackName);
        Assert.Equal(["Dawn.json"], temp.SceneFiles());

        Assert.Null(library.Delete());
        Assert.Equal("Scene 1", library.CurrentName);
        Assert.Equal(["Scene 1.json"], temp.SceneFiles());
        Assert.Equal("Track 1", Assert.Single(state.Scene.Tracks).Name);
    }

    [Fact]
    public void ARefusedOpenAfterDeletingLeavesNoSceneToSave()
    {
        Save("Dawn", "Crane");
        Save("Dusk", "Dolly");
        library.Open("Dawn");
        LiveTwoPoints(state);
        Assert.Equal(CameraMode.Live, state.Mode);

        Assert.Equal("A scene can't be loaded while Live.", library.Delete());

        Assert.Equal("", library.CurrentName);
        Assert.Null(library.SaveNow());
        Assert.Equal(["Dusk.json"], temp.SceneFiles());
    }

    [Fact]
    public void DeletingIsRefusedWhenTheFolderHasGone()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        Directory.Delete(temp.Scenes, recursive: true);

        Assert.StartsWith("Could not delete Dawn:", library.Delete());
        Assert.Equal("Dawn", library.CurrentName);
    }

    [Fact]
    public void SaveNowWritesOnlyAChangedScene()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        var file = Path.Combine(temp.Scenes, "Dawn.json");

        File.Delete(file);
        Assert.Null(library.SaveNow());
        Assert.False(File.Exists(file));

        RenameFirstTrack("Jib");
        Assert.Null(library.SaveNow());
        Assert.Equal("Jib", FirstTrackIn(temp, "Dawn"));

        File.Delete(file);
        Assert.Null(library.SaveNow());
        Assert.False(File.Exists(file));
    }

    [Fact]
    public void TickSavesOnceTheChangeIsDue()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        RenameFirstTrack("Jib");

        // The change is first seen at 10 s, so it is due at 10 + SaveDebounce.DelaySeconds (1 s) = 11 s.
        Assert.Null(library.Tick(10.0));
        Assert.Null(library.Tick(10.9));
        Assert.Equal("Crane", FirstTrackIn(temp, "Dawn"));

        Assert.Null(library.Tick(11.0));
        Assert.Equal("Jib", FirstTrackIn(temp, "Dawn"));
    }

    [Fact]
    public void AFailingAutosaveIsSignalledAfterEachEditAndToldOnceUntilASaveSucceeds()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        temp.BlockSaving("Dawn");
        RenameFirstTrack("Jib");

        // Each change is due SaveDebounce.DelaySeconds (1 s) after it is first seen: 10 + 1 = 11 s.
        Assert.Null(library.Tick(10.0));
        AssertFailed(tell: true, library.Tick(11.0));
        Assert.Null(library.Tick(11.1));

        // Another change waits its own second, 20 + 1 = 21 s, then fails the same way.
        RenameFirstTrack("Dolly");
        Assert.Null(library.Tick(20.0));
        AssertFailed(tell: false, library.Tick(21.0));
        Assert.Null(library.Tick(21.1));
        Assert.Equal("Crane", FirstTrackIn(temp, "Dawn"));

        // The failed save is still being retried, so it goes through as soon as it can.
        temp.UnblockSaving("Dawn");
        Assert.Null(library.Tick(21.2));
        Assert.Equal("Dolly", FirstTrackIn(temp, "Dawn"));

        // 30 + 1 = 31 s.
        temp.BlockSaving("Dawn");
        RenameFirstTrack("Slider");
        Assert.Null(library.Tick(30.0));
        AssertFailed(tell: true, library.Tick(31.0));
    }

    [Fact]
    public void WritingANewSceneCountsAsASaveSoALaterFailureIsTold()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        temp.BlockSaving("Dawn");
        RenameFirstTrack("Jib");

        // Each change is due SaveDebounce.DelaySeconds (1 s) after it is first seen: 11 s, then 21 s.
        Assert.Null(library.Tick(10.0));
        AssertFailed(tell: true, library.Tick(11.0));

        Assert.Null(library.Delete());
        Assert.Equal("Scene 1", library.CurrentName);
        temp.BlockSaving("Scene 1");
        RenameFirstTrack("Dolly");

        Assert.Null(library.Tick(20.0));
        var failure = library.Tick(21.0);
        Assert.StartsWith("Could not save Scene 1:", failure?.Refusal);
        Assert.True(failure?.Tell);
    }

    [Fact]
    public void AnAutosaveFailingForAnotherReasonIsNotToldAgain()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        temp.BlockSaving("Dawn");
        RenameFirstTrack("Jib");

        // Due SaveDebounce.DelaySeconds (1 s) after it is first seen: 10 + 1 = 11 s.
        Assert.Null(library.Tick(10.0));
        var blocked = library.Tick(11.0);
        AssertFailed(tell: true, blocked);

        Directory.Delete(temp.Scenes, recursive: true);
        var gone = library.Tick(11.1);
        AssertFailed(tell: false, gone);
        Assert.NotEqual(blocked!.Value.Refusal, gone!.Value.Refusal);
    }

    [Fact]
    public void AnAutosaveWhoseReasonNamesTheTimeIsToldOnce()
    {
        var now = new DateTime(2026, 1, 2, 3, 4, 5);
        using var dated = new TempFolder(() => now);
        var older = new SceneLibrary(
            dated.Folder,
            () => state.Scene,
            state.LoadScene,
            () => state.LoadRefusal,
            new UnreadableNotices()
        );
        dated.WriteFormatOne("Dawn");
        // A file where each second's backup folder goes, so the refusal names that folder.
        Directory.CreateDirectory(dated.Folder.BackupsDir);
        File.WriteAllText(Path.Combine(dated.Folder.BackupsDir, "v1-2026-01-02_03-04-05"), "");
        File.WriteAllText(Path.Combine(dated.Folder.BackupsDir, "v1-2026-01-02_03-04-06"), "");
        Assert.Null(older.Open("Dawn"));
        RenameFirstTrack("Jib");

        // Due SaveDebounce.DelaySeconds (1 s) after it is first seen: 10 + 1 = 11 s.
        Assert.Null(older.Tick(10.0));
        var first = older.Tick(11.0);
        AssertFailed(tell: true, first);
        Assert.Contains("03-04-05", first!.Value.Refusal);

        now = now.AddSeconds(1);
        var second = older.Tick(12.0);
        AssertFailed(tell: false, second);
        Assert.Contains("03-04-06", second!.Value.Refusal);
    }

    /// <summary>Asserts <paramref name="failure"/> is a failed save of Dawn, to be told to the player or not.</summary>
    private static void AssertFailed(bool tell, AutosaveFailure? failure)
    {
        Assert.NotNull(failure);
        Assert.StartsWith("Could not save Dawn:", failure.Value.Refusal);
        Assert.Equal(tell, failure.Value.Tell);
    }

    [Fact]
    public void LoadingCountsTheSessionsSceneAsSaved()
    {
        var scene = Named("Crane");
        temp.Folder.SaveScene("Dawn", SceneEditing.SetHidden(scene, [scene.Tracks[0].Id], true));
        library.Open("Dawn");
        var file = Path.Combine(temp.Scenes, "Dawn.json");
        File.Delete(file);

        // LoadScene shows the hidden first track, so the session holds a new scene that must count as saved.
        Assert.Null(library.Tick(0.0));
        Assert.Null(library.Tick(5.0));
        Assert.Null(library.SaveNow());
        Assert.False(File.Exists(file));
    }

    [Fact]
    public void SuggestionsSkipUnreadableFiles()
    {
        Save("Scene 1", "Crane");
        File.WriteAllText(Path.Combine(temp.Scenes, "Scene 2.json"), "{");
        File.WriteAllText(Path.Combine(temp.Scenes, "Scene 1 copy.json"), "{");
        library.Open("Scene 1");

        // Scene 1 is read and Scene 2 isn't, but both are taken; so is Scene 1 copy.
        Assert.Equal("Scene 3", library.NewSuggestion());
        Assert.Equal("Scene 1 copy 2", library.CopySuggestion());
        Assert.Null(library.New(library.NewSuggestion()));
    }

    [Fact]
    public void CopySuggestionByNameSkipsUnreadableFilesForAnyScene()
    {
        Save("Scene 1", "Crane");
        File.WriteAllText(Path.Combine(temp.Scenes, "Scene 2.json"), "{");
        File.WriteAllText(Path.Combine(temp.Scenes, "Scene 1 copy.json"), "{");
        library.Open("Scene 1");

        // Scene 1 copy is taken by the unreadable file, so the open scene's suggestion skips to copy 2.
        Assert.Equal("Scene 1 copy 2", library.CopySuggestion("Scene 1"));
        // Scene 2 copy is free, even though Scene 2 itself is only picked from the unreadable listing.
        Assert.Equal("Scene 2 copy", library.CopySuggestion("Scene 2"));
    }

    [Fact]
    public void NameRefusalCountsUnreadableFilesAndLetsARenameKeepItsName()
    {
        Save("Dawn", "Crane");
        File.WriteAllText(Path.Combine(temp.Scenes, "Broken.json"), "{");
        library.Open("Dawn");

        Assert.Equal("A scene with that name exists.", library.NameRefusal(" broken "));
        Assert.Equal("A scene with that name exists.", library.NameRefusal("DAWN"));
        Assert.Null(library.NameRefusal("DAWN", renaming: "Dawn"));
        Assert.Equal("A scene with that name exists.", library.NameRefusal("Broken", renaming: "Dawn"));
        Assert.Null(library.NameRefusal("Dusk"));
    }

    [Fact]
    public void NameRefusalAllowsTheNameBeingRenamedForAnyScene()
    {
        Save("Dawn", "Crane");
        Save("Dusk", "Dolly");
        library.Open("Dawn");

        Assert.Null(library.NameRefusal("DUSK", renaming: "Dusk"));
        Assert.Equal("A scene with that name exists.", library.NameRefusal("Dawn", renaming: "Dusk"));
    }

    [Fact]
    public void RecreatingIsRefusedWhenAFileHasTheFoldersName()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        Directory.Delete(temp.Folder.Root, recursive: true);
        File.WriteAllText(temp.Folder.Root, "");

        Assert.StartsWith("Could not create the save folder:", library.Recreate());
        Assert.Equal("Dawn", library.CurrentName);
    }

    [Fact]
    public void RecreatingPutsTheOpenSceneBackAndKeepsUndo()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        RenameFirstTrack("Jib");
        Assert.Null(library.SaveNow());
        Directory.Delete(temp.Folder.Root, recursive: true);

        Assert.Null(library.Recreate());

        // Written even though nothing changed since the last save, since the file went with the folder.
        Assert.True(temp.Folder.Exists);
        Assert.Equal(["Dawn.json"], temp.SceneFiles());
        Assert.Equal("Jib", FirstTrackIn(temp, "Dawn"));
        Assert.Equal("Dawn", library.CurrentName);
        Assert.True(state.CanUndo);
    }

    [Fact]
    public void ChoosingAFolderForTheFirstTimeReopensAtTheLastScene() =>
        Assert.Equal(FolderChange.Reopen, SceneLibrary.Change(null, temp.Parent, ready: false, sceneOpen: false));

    [Fact]
    public void ChoosingTheOpenFolderAgainKeepsIt() =>
        Assert.Equal(
            FolderChange.Keep,
            SceneLibrary.Change(temp.Parent, temp.Parent.ToUpperInvariant(), ready: true, sceneOpen: true)
        );

    [Fact]
    public void ChoosingTheLostFolderWithASceneOpenRecreatesIt() =>
        Assert.Equal(
            FolderChange.Recreate,
            SceneLibrary.Change(temp.Parent, temp.Parent, ready: false, sceneOpen: true)
        );

    [Fact]
    public void ChoosingTheLostFolderWithNoSceneOpenReopensIt() =>
        Assert.Equal(
            FolderChange.Reopen,
            SceneLibrary.Change(temp.Parent, temp.Parent, ready: false, sceneOpen: false)
        );

    [Fact]
    public void ChoosingAnotherFolderMoves() =>
        Assert.Equal(
            FolderChange.Move,
            SceneLibrary.Change(temp.Parent, Path.Combine(temp.Parent, "other"), ready: true, sceneOpen: true)
        );

    [Fact]
    public void StartingWhileLiveIsRefusedAndNeverPreparesTheFolder()
    {
        LiveTwoPoints(state);
        var prepared = false;

        var result = library.Start(
            "Dawn",
            () =>
            {
                prepared = true;
                return null;
            }
        );

        Assert.Equal((false, "A scene can't be loaded while Live."), result);
        Assert.False(prepared);
        Assert.Empty(temp.SceneFiles());
    }

    [Fact]
    public void StartingIsRefusedWhenTheFolderCantBePrepared()
    {
        Assert.Equal((false, "No room."), library.Start(null, () => "No room."));

        Assert.Empty(temp.SceneFiles());
        Assert.Equal("", library.CurrentName);
    }

    [Fact]
    public void StartingPreparesTheFolderThenOpensTheLastScene()
    {
        // Dawn comes first by name, so opening Dusk shows the last scene was asked for; both only exist once prepared.
        var result = library.Start(
            "Dusk",
            () =>
            {
                Save("Dawn", "Crane");
                Save("Dusk", "Dolly");
                return null;
            }
        );

        Assert.Equal((true, null), result);
        Assert.Equal("Dusk", library.CurrentName);
        Assert.Equal("Dolly", EditedTrackName);
    }

    [Fact]
    public void StartingUsesAFolderWhoseSceneCantBeOpened()
    {
        temp.BlockSaving("Scene 1");

        var (used, refusal) = library.Start(null, () => null);

        Assert.True(used);
        Assert.StartsWith("Could not save Scene 1:", refusal);
    }

    [Fact]
    public void MovingSavesTheOpenSceneHereAndOpensTheNewFoldersFirstScene()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        RenameFirstTrack("Jib");
        other.Folder.SaveScene("Alpha", Named("Dolly"));

        Assert.Equal((true, null), MoveTo(next));

        Assert.Equal("Jib", FirstTrackIn(temp, "Dawn"));
        Assert.Equal("Alpha", next.CurrentName);
        Assert.Equal("Dolly", EditedTrackName);
    }

    [Fact]
    public void MovingFromAGoneFolderCarriesTheOpenSceneAndKeepsUndo()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        RenameFirstTrack("Jib");
        Directory.Delete(temp.Folder.Root, recursive: true);

        Assert.Equal((true, null), MoveTo(next));

        Assert.Equal("Dawn", next.CurrentName);
        Assert.Equal(["Dawn.json"], other.SceneFiles());
        Assert.Equal("Jib", FirstTrackIn(other, "Dawn"));
        Assert.True(state.CanUndo);
    }

    [Fact]
    public void MovingFromAGoneFolderCarriesASceneSavedBeforeItWent()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        Assert.Null(library.SaveNow());
        Directory.Delete(temp.Folder.Root, recursive: true);

        Assert.Equal((true, null), MoveTo(next));

        // Nothing changed since the last save, but that file went with the folder.
        Assert.Equal("Crane", FirstTrackIn(other, "Dawn"));
        Assert.Equal("Dawn", next.CurrentName);
    }

    [Fact]
    public void ACarriedSceneNeverOverwritesOneOfItsName()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        other.Folder.SaveScene("Dawn", Named("Dolly"));
        Directory.Delete(temp.Folder.Root, recursive: true);

        Assert.Equal((true, null), MoveTo(next));

        // SceneNames.CopyOf appends " copy" to the name, then a number, the first not taken
        // (Numbered("Dawn copy", existing)). Only "Dawn" exists in other's folder, so "Dawn copy" is free.
        const string copy = "Dawn copy";
        Assert.Equal(copy, next.CurrentName);
        Assert.Equal("Dolly", FirstTrackIn(other, "Dawn"));
        Assert.Equal("Crane", FirstTrackIn(other, copy));
    }

    [Fact]
    public void ACarriedSceneAutosavesUnderItsNewName()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        other.Folder.SaveScene("Dawn", Named("Dolly"));
        Directory.Delete(temp.Folder.Root, recursive: true);
        Assert.Equal((true, null), MoveTo(next));
        RenameFirstTrack("Jib");

        // The change is first seen at 10 s, so it is due at 10 + SaveDebounce.DelaySeconds (1 s) = 11 s.
        Assert.Null(next.Tick(10.0));
        Assert.Null(next.Tick(11.0));

        Assert.Equal("Jib", FirstTrackIn(other, "Dawn copy"));
        Assert.Equal("Dolly", FirstTrackIn(other, "Dawn"));
    }

    [Fact]
    public void ACarriedSceneCountsAsSaved()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        Directory.Delete(temp.Folder.Root, recursive: true);
        Assert.Equal((true, null), MoveTo(next));
        var file = Path.Combine(other.Scenes, "Dawn.json");
        File.Delete(file);

        // Nothing changed since the carry wrote it, so nothing writes it again.
        Assert.Null(next.Tick(0.0));
        Assert.Null(next.Tick(5.0));
        Assert.Null(next.SaveNow());
        Assert.False(File.Exists(file));
    }

    [Fact]
    public void MovingIsRefusedWhenTheSceneCanBeSavedInNeitherFolder()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        Directory.Delete(temp.Folder.Root, recursive: true);
        Directory.Delete(other.Folder.Root, recursive: true);

        var (moved, refusal) = MoveTo(next);

        Assert.False(moved);
        Assert.StartsWith("Could not save Dawn:", refusal);
        Assert.Equal("Dawn", library.CurrentName);
        Assert.Equal("", next.CurrentName);
    }

    [Fact]
    public void MovingWithNoSceneOpenOpensTheNewFolder()
    {
        other.Folder.SaveScene("Alpha", Named("Dolly"));

        Assert.Equal((true, null), MoveTo(next));

        Assert.Equal("Alpha", next.CurrentName);
    }

    [Fact]
    public void MovingWhileLiveIsRefusedAndTheOpenSceneStillSavesWhereItWas()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        other.Folder.SaveScene("Alpha", Named("Dolly"));
        LiveTwoPoints(state);
        var there = File.ReadAllBytes(other.ScenePath("Alpha"));

        Assert.Equal((false, "A scene can't be loaded while Live."), MoveTo(next));

        Assert.Equal(["Alpha.json"], other.SceneFiles());
        Assert.Equal(there, File.ReadAllBytes(other.ScenePath("Alpha")));
        Assert.Equal("Dawn", library.CurrentName);

        // The file is gone, so only a save here can put the edited scene back.
        File.Delete(temp.ScenePath("Dawn"));
        state.Edit();
        RenameFirstTrack("Jib");
        Assert.Null(library.SaveNow());
        Assert.Equal("Jib", FirstTrackIn(temp, "Dawn"));
        Assert.Equal(["Alpha.json"], other.SceneFiles());
    }

    [Fact]
    public void MovingWhileLiveToAnEmptyFolderLeavesItEmpty()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        LiveTwoPoints(state);

        Assert.Equal((false, "A scene can't be loaded while Live."), MoveTo(next));

        Assert.Empty(other.SceneFiles());
        Assert.Equal("Dawn", library.CurrentName);
    }

    [Fact]
    public void AMoveRefusedWhileLiveNeverPreparesTheNewFolder()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        LiveTwoPoints(state);
        var prepared = false;

        library.MoveTo(
            next,
            () =>
            {
                prepared = true;
                return null;
            }
        );

        Assert.False(prepared);
    }

    [Fact]
    public void MovingIsRefusedWhenTheNewFolderCantBePrepared()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");

        Assert.Equal((false, "No room."), library.MoveTo(next, () => "No room."));

        Assert.Empty(other.SceneFiles());
        AssertStillSavesHere();
    }

    [Fact]
    public void MovingWhileLiveFromAFolderThatRefusesWritesCarriesTheOpenScene()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        other.Folder.SaveScene("Alpha", Named("Dolly"));
        LiveTwoPoints(state);
        temp.BlockSaving("Dawn");

        Assert.Equal((true, null), MoveTo(next));

        Assert.Equal("Dawn", next.CurrentName);
        Assert.Equal(["Alpha.json", "Dawn.json"], other.SceneFiles());
        Assert.Equal("Crane", FirstTrackIn(other, "Dawn"));

        state.Edit();
        RenameFirstTrack("Jib");
        Assert.Null(next.SaveNow());
        Assert.Equal("Jib", FirstTrackIn(other, "Dawn"));
    }

    [Fact]
    public void ASceneIsNotCarriedIntoAFolderThatCantBePrepared()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        temp.BlockSaving("Dawn");

        Assert.Equal((false, "No room."), library.MoveTo(next, () => "No room."));

        Assert.Empty(other.SceneFiles());
        temp.UnblockSaving("Dawn");
        AssertStillSavesHere();
    }

    [Fact]
    public void ASceneIsCarriedIntoAFolderThatPreparingMakes()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        temp.BlockSaving("Dawn");
        // Nothing can be written in the new folder until it's made.
        Directory.Delete(other.Folder.Root, recursive: true);

        var moved = library.MoveTo(
            next,
            () =>
            {
                other.Folder.Create();
                return null;
            }
        );

        Assert.Equal((true, null), moved);
        Assert.Equal("Dawn", next.CurrentName);
        Assert.Equal(["Dawn.json"], other.SceneFiles());
        Assert.Equal("Crane", FirstTrackIn(other, "Dawn"));
    }

    [Fact]
    public void MovingWhileLiveWithNoSceneOpenIsRefused()
    {
        LiveTwoPoints(state);

        Assert.Equal((false, "A scene can't be loaded while Live."), MoveTo(next));

        Assert.Empty(other.SceneFiles());
    }

    [Fact]
    public void MovingFromAGoneFolderWhileLiveCarriesTheOpenScene()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        LiveTwoPoints(state);
        Directory.Delete(temp.Folder.Root, recursive: true);

        Assert.Equal((true, null), MoveTo(next));

        Assert.Equal("Dawn", next.CurrentName);
        Assert.Equal("Crane", FirstTrackIn(other, "Dawn"));
    }

    [Fact]
    public void MovingIsRefusedWhenTheNewFoldersFirstSceneCantBeRead()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        other.Folder.SaveScene("Alpha", Named("Dolly"));
        other.Folder.SaveScene("Beta", Named("Dolly"));

        // Listing skips a file it can't read, so the scene to open has to break after it is listed. Files are listed in
        // the order the file system gives: the last one is broken, and reporting it breaks the first.
        var files = Directory.GetFiles(other.Scenes);
        File.WriteAllText(files[^1], "{");
        var breaking = new SceneFolder(other.Folder.Root, (_, _) => File.WriteAllText(files[0], "{"));
        var broken = new SceneLibrary(
            breaking,
            () => state.Scene,
            state.LoadScene,
            () => state.LoadRefusal,
            new UnreadableNotices()
        );

        var (moved, refusal) = MoveTo(broken);

        Assert.False(moved);
        Assert.StartsWith($"Could not open {Path.GetFileNameWithoutExtension(files[0])}:", refusal);
        AssertStillSavesHere();
    }

    [Fact]
    public void MovingIsRefusedWhenTheNewFolderCantHoldANewScene()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        other.BlockSaving("Scene 1");

        var (moved, refusal) = MoveTo(next);

        Assert.False(moved);
        Assert.StartsWith("Could not save Scene 1:", refusal);
        AssertStillSavesHere();
    }

    /// <summary>Asserts Dawn is still open in the first folder, and an edit to it is saved there.</summary>
    private void AssertStillSavesHere()
    {
        Assert.Equal("Dawn", library.CurrentName);
        Assert.Equal("Crane", EditedTrackName);
        RenameFirstTrack("Jib");
        Assert.Null(library.SaveNow());
        Assert.Equal("Jib", FirstTrackIn(temp, "Dawn"));
    }

    [Fact]
    public void ASelectedPlaylistIsSaved()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");
        Assert.Null(state.NewPlaylist("Second"));
        Assert.Null(library.SaveNow());
        var first = state.Scene.Playlists[0].Id;

        Assert.Null(state.SelectPlaylist(first));
        Assert.Null(library.SaveNow());

        Assert.Equal(first, temp.Folder.LoadScene("Dawn").SelectedPlaylistId);
    }

#if DEBUG
    [Fact]
    public void ReplacingAnotherSceneSavesTheOpenOneThenOpensTheReplacement()
    {
        Save("Dawn", "Crane");
        Save("Test", "Old");
        library.Open("Dawn");
        RenameFirstTrack("Jib");

        Assert.Null(library.Replace("Test", Named("New")));

        Assert.Equal("Jib", FirstTrackIn(temp, "Dawn"));
        Assert.Equal("New", FirstTrackIn(temp, "Test"));
        Assert.Equal("Test", library.CurrentName);
        Assert.Equal("New", EditedTrackName);
    }

    [Fact]
    public void ReplacingWithANameNoSceneHasMakesTheFile()
    {
        Save("Dawn", "Crane");
        library.Open("Dawn");

        Assert.Null(library.Replace("Test", Named("New")));

        Assert.Equal(["Dawn.json", "Test.json"], temp.SceneFiles());
        Assert.Equal("Test", library.CurrentName);
        Assert.Equal("New", FirstTrackIn(temp, "Test"));
    }

    [Theory]
    [InlineData("Test")]
    [InlineData("TEST")]
    public void ReplacingTheOpenSceneDropsItsEditsAndAutosaveWritesNothing(string name)
    {
        Save("Test", "Old");
        library.Open("Test");
        RenameFirstTrack("Edited");
        Assert.Null(library.Tick(10.0));

        Assert.Null(library.Replace(name, Named("New")));

        Assert.Equal("New", EditedTrackName);
        Assert.False(state.CanUndo);
        Assert.Equal("New", FirstTrackIn(temp, name));

        // Marked on disk, so any write would show; an edit is due SaveDebounce.DelaySeconds (1 s) after it's seen.
        File.WriteAllText(temp.ScenePath(name), "untouched");
        Assert.Null(library.Tick(11.0));
        Assert.Null(library.Tick(12.5));
        Assert.Null(library.SaveNow());
        Assert.Equal("untouched", File.ReadAllText(temp.ScenePath(name)));
    }

    [Fact]
    public void AnEditAfterReplacingIsSavedToTheReplacement()
    {
        Save("Test", "Old");
        library.Open("Test");
        Assert.Null(library.Replace("Test", Named("New")));

        RenameFirstTrack("Staged");
        Assert.Null(library.SaveNow());

        Assert.Equal("Staged", FirstTrackIn(temp, "Test"));
    }

    [Theory]
    [InlineData("Dawn")]
    [InlineData("Dusk")]
    public void ReplacingWhileTheSessionCantLoadWritesNothing(string name)
    {
        Save("Dawn", "Crane");
        Save("Dusk", "Dolly");
        library.Open("Dawn");
        LiveTwoPoints(state);

        Assert.Equal("A scene can't be loaded while Live.", library.Replace(name, Named("New")));

        // Dawn has unsaved points, which aren't saved either.
        Assert.Equal(2, state.Scene.Tracks[0].Points.Count);
        Assert.Equal("Dawn", library.CurrentName);
        Assert.Equal("Crane", FirstTrackIn(temp, "Dawn"));
        Assert.Empty(temp.Folder.LoadScene("Dawn").Tracks[0].Points);
        Assert.Equal("Dolly", FirstTrackIn(temp, "Dusk"));
    }

    [Fact]
    public void ReplacingIsRefusedWhenTheOpenSceneCantBeSaved()
    {
        Save("Dawn", "Crane");
        Save("Test", "Old");
        library.Open("Dawn");
        RenameFirstTrack("Jib");
        temp.BlockSaving("Dawn");

        Assert.StartsWith("Could not save Dawn:", library.Replace("Test", Named("New")));

        Assert.Equal("Dawn", library.CurrentName);
        Assert.Equal("Jib", EditedTrackName);
        Assert.Equal("Old", FirstTrackIn(temp, "Test"));
    }

    [Fact]
    public void ReplacingTheOpenSceneNeverTriesToSaveIt()
    {
        Save("Test", "Old");
        library.Open("Test");
        RenameFirstTrack("Edited");
        temp.BlockSaving("Test");
        // The same folder again where file names ignore case.
        temp.BlockSaving("TEST");

        // Refused for the replacement, in the case it was asked for by, not for the open scene.
        Assert.StartsWith("Could not save TEST:", library.Replace("TEST", Named("New")), StringComparison.Ordinal);
    }
#endif
}

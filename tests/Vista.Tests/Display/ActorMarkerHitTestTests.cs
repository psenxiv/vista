using System.Numerics;
using Vista.Core.Display;
using Xunit;

namespace Vista.Tests.Display;

public class ActorMarkerHitTestTests
{
    private const int Selected = 1;
    private const int Other = 2;
    private const float CharacterReach = 24f;

    private static ActorMarker Character(float x, int? row = null) => new(new Vector2(x, 0f), row, null, true);

    private static ActorMarker Action(float x, int row) => new(new Vector2(x, 0f), row, 0, false);

    private static int? Hit(params ActorMarker[] markers) =>
        ActorMarkerHitTest.Nearest(markers, Selected, Vector2.Zero, CharacterReach);

    [Theory]
    // The reach given for a character, 24 px, and 13 for anything else.
    [InlineData(24f, true)]
    [InlineData(24.1f, false)]
    public void ACharacterIsReachedFromFurther(float x, bool hit) => Assert.Equal(hit ? 0 : null, Hit(Character(x)));

    [Theory]
    [InlineData(13f, true)]
    [InlineData(13.1f, false)]
    public void AnActionIsReachedFromNearer(float x, bool hit) => Assert.Equal(hit ? 0 : null, Hit(Action(x, Other)));

    [Fact]
    public void TheNearestOfAKindIsHit() =>
        Assert.Equal(1, Hit(Action(9f, Other), Action(3f, Other), Action(6f, Other)));

    [Fact]
    public void OfThoseAsNearTheLaterIsHit() => Assert.Equal(1, Hit(Action(5f, Other), Action(5f, Other)));

    [Theory]
    // The selected row's own is hit until the character is 6 px nearer.
    [InlineData(5f, 0f, 0)]
    [InlineData(7f, 0f, 1)]
    // The character only 5 px nearer isn't enough.
    [InlineData(7f, 2f, 0)]
    public void TheSelectedRowsOwnComeBeforeCharacters(float action, float character, int hit) =>
        Assert.Equal(hit, Hit(Action(action, Selected), Character(character)));

    [Theory]
    [InlineData(5f, 0f, 0)]
    [InlineData(7f, 0f, 1)]
    public void CharactersComeBeforeOtherRows(float character, float action, int hit) =>
        Assert.Equal(hit, Hit(Character(character), Action(action, Other)));

    [Fact]
    public void WithNoRowSelectedACharacterComesBeforeTheirOwnStart() =>
        Assert.Equal(
            0,
            ActorMarkerHitTest.Nearest(
                [Character(4f, Other), new(Vector2.Zero, Other, null, false)],
                null,
                Vector2.Zero,
                CharacterReach
            )
        );

    [Fact]
    public void WhatIsOffScreenIsNotHit() => Assert.Null(Hit(new ActorMarker(null, Selected, 0, false)));
}

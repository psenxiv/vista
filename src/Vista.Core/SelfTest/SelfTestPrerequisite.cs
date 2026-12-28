#if DEBUG
namespace Vista.Core.SelfTest;

/// <summary>One thing a self-test run needs: its light's label, whether it's met, and what to say when it isn't.</summary>
public sealed record SelfTestPrerequisite(string Label, bool Met, string WhenUnmet);
#endif

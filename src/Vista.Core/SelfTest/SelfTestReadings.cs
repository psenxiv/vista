#if DEBUG
using Vista.Core.Session;

namespace Vista.Core.SelfTest;

/// <summary>What the plugin read to tell whether a run can start: whether the lead and the partner are chosen, present and drawn with a human model, the lead's height, the ground under them and at each start and mark (null where there's none), and how many others a shot could take for the lead.</summary>
public readonly record struct SelfTestReadings(
    bool InGpose,
    CameraMode Mode,
    bool LeadReady,
    bool PartnerReady,
    float? LeadY,
    float? UnderLead,
    IReadOnlyList<(string Place, float? Height)> Places,
    int Namesakes,
    bool Stopped
);
#endif

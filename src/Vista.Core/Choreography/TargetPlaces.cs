using System.Numerics;

namespace Vista.Core.Choreography;

/// <summary>Where <paramref name="target"/> is at <paramref name="time"/>, or null when it has no place: nobody, the camera, or someone missing.</summary>
public delegate Vector3? TargetPlaces(ActorTarget target, double time);

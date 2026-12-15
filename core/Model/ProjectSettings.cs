namespace Hausplaner.Core.Model;

/// <summary>Project-wide settings in mm.</summary>
/// <param name="NorthAngle">Where north lies in the plan, in degrees counter-clockwise from „up“ (+Y): 0 = north is up,
/// 90 = north points left. Used for the sun position in 3D.</param>
public sealed record ProjectSettings(int MaxRiser = 180, int Tread = 280, int GridSize = 100, int NorthAngle = 0);

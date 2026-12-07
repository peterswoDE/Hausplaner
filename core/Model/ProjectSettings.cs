namespace Hausplaner.Core.Model;

/// <summary>Project-wide settings in mm.</summary>
public sealed record ProjectSettings(int MaxRiser = 180, int Tread = 280, int GridSize = 100);

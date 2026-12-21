namespace CleanArchitecture.Domain.Enums;

/// <summary>
/// Which part of a slide's images stays visible when the banner crops them (D55): the banner is wider than most photos,
/// so their top or bottom is cut. Applies to every image of a collage.
/// </summary>
public enum HomepageImageFocus
{
    Top = 1,
    Center = 2,
    Bottom = 3
}

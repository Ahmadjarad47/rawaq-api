namespace Rawaq.Application.Abstractions.Documents;

/// <summary>The paper of the door sticker sheet (spec 19 section 6): 24 labels on an A4 sheet, or one label 100x60 mm per page for a thermal printer.</summary>
public enum StickerLayout
{
    /// <summary><c>a4-24</c>: A4, 3 columns x 8 rows of 63.5 x 33.9 mm labels.</summary>
    A424 = 0,

    /// <summary><c>label-100x60</c>: one 100 x 60 mm page per label.</summary>
    Label100x60 = 1,
}

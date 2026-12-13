using System.Text;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Surveys.Common;

/// <summary>
/// The note of a quote made from a survey (spec 21 R11 and R12): where it came from (with <c>(2/3)</c> when the survey made several quotes) and, for every line, the rooms with their direction and wall depth, which do
/// not change the price so they travel in the notes. Cut to the length a quote note may have.
/// </summary>
internal static class SurveyQuoteNotes
{
    public static string Build(Survey survey, IReadOnlyList<SurveyLineGroup> lines, int index, int total)
    {
        var text = new StringBuilder("من القياس ").Append(survey.No);
        if (total > 1)
        {
            text.Append(" (").Append(index).Append('/').Append(total).Append(')');
        }

        for (var i = 0; i < lines.Count; i++)
        {
            text.Append('\n').Append(i + 1).Append(") ").Append(lines[i].Width).Append('×').Append(lines[i].Height).Append(": ");
            text.Append(string.Join("، ", lines[i].Openings.OrderBy(o => o.Position).Select(Describe)));
        }

        var note = text.ToString();
        return note.Length <= CrmRules.NotesMaxLength ? note : note[..(CrmRules.NotesMaxLength - 1)] + "…";
    }

    private static string Describe(SurveyOpening opening)
    {
        var parts = new List<string> { opening.Label, DirectionName(opening.Direction) };
        if (opening.WallDepth is { } wall)
        {
            parts.Add($"حيط {wall} سم");
        }

        if (opening.Qty > 1)
        {
            parts.Add($"× {opening.Qty}");
        }

        return string.Join(" - ", parts);
    }

    /// <summary>The direction in Arabic, as the sheet prints it.</summary>
    public static string DirectionName(OpeningDirection direction) => direction switch
    {
        OpeningDirection.LeftIn => "يسار للداخل",
        OpeningDirection.RightIn => "يمين للداخل",
        OpeningDirection.LeftOut => "يسار للخارج",
        OpeningDirection.RightOut => "يمين للخارج",
        OpeningDirection.Double => "جناحين",
        _ => "سحاب",
    };
}

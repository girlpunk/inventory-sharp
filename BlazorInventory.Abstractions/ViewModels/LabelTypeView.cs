using BlazorInventory.Abstractions.Models;
using Humanizer;

namespace BlazorInventory.Abstractions.ViewModels;

public class LabelTypeView
{
    public LabelType LabelType { get; set; }
    public string DisplayName { get; set; }

    public static List<LabelTypeView> GetLabelTypes() =>
    [
        .. Enum.GetValues<LabelType>()
            .Select<LabelType, LabelTypeView>(static l => new LabelTypeView()
            {
                LabelType = l,
                DisplayName = l.Humanize(),
            }),
    ];
}
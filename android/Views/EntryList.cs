using Avalonia.Controls;

namespace Slipway.Views;

// Recycle the row itself, not a presenter that rebuilds the row at each letter.
public sealed class EntryList : ItemsControl
{
    protected override Type StyleKeyOverride => typeof(ItemsControl);

    protected override Control CreateContainerForItemOverride(object? item, int index, object? recycleKey) =>
        ItemTemplate!.Build(item)!;

    protected override void PrepareContainerForItemOverride(Control container, object? item, int index) =>
        container.DataContext = item;

    protected override void ClearContainerForItemOverride(Control container) =>
        container.DataContext = null;
}

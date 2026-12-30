using Avalonia.Markup.Xaml;

namespace Slipway;

public partial class SlipwayApp : Avalonia.Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);
}

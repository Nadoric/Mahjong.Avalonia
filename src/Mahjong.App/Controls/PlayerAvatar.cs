using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;

namespace Mahjong.App.Controls
{
    public sealed class PlayerAvatar : Control
    {
        public static readonly StyledProperty<int> AvatarIdProperty =
            AvaloniaProperty.Register<PlayerAvatar, int>(nameof(AvatarId), -1);

        public static readonly StyledProperty<bool> IsCurrentProperty =
            AvaloniaProperty.Register<PlayerAvatar, bool>(nameof(IsCurrent));

        public int AvatarId
        {
            get => GetValue(AvatarIdProperty);
            set => SetValue(AvatarIdProperty, value);
        }

        public bool IsCurrent
        {
            get => GetValue(IsCurrentProperty);
            set => SetValue(IsCurrentProperty, value);
        }

        static PlayerAvatar()
        {
            AffectsRender<PlayerAvatar>(AvatarIdProperty, IsCurrentProperty);
        }

        public override void Render(DrawingContext context)
        {
            base.Render(context);
            AvatarPainter.Draw(context, new Rect(Bounds.Size), AvatarId, IsCurrent);
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == AvatarIdProperty)
            {
                var name = AvatarPainter.Name(AvatarId);
                ToolTip.SetTip(this, name);
                AutomationProperties.SetName(this, name);
            }
        }
    }
}

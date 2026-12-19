using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
using Windows.UI.ViewManagement;

namespace TheRichScript_WinUI.Views;

internal sealed class WorkspaceEntrance
{
    private readonly UISettings preferences = new();
    private CompositionAnimationGroup? animation;

    internal void Stop(UIElement target)
    {
        if (animation != null) target.StopAnimation(animation);
    }

    internal void Play(UIElement target)
    {
        if (!preferences.AnimationsEnabled) return;
        if (animation == null)
        {
            var compositor = ElementCompositionPreview.GetElementVisual(target).Compositor;
            var ease = compositor.CreateCubicBezierEasingFunction(new Vector2(0.1f, 0.9f), new Vector2(0.2f, 1f));
            var slide = compositor.CreateVector3KeyFrameAnimation();
            slide.Target = nameof(UIElement.Translation);
            slide.StopBehavior = AnimationStopBehavior.SetToFinalValue;
            slide.Duration = TimeSpan.FromMilliseconds(210);
            slide.InsertKeyFrame(0, new Vector3(0, 24, 0));
            slide.InsertKeyFrame(1, Vector3.Zero, ease);
            var fade = compositor.CreateScalarKeyFrameAnimation();
            fade.Target = nameof(UIElement.Opacity);
            fade.StopBehavior = AnimationStopBehavior.SetToFinalValue;
            fade.Duration = TimeSpan.FromMilliseconds(145);
            fade.InsertKeyFrame(0, 0.25f);
            fade.InsertKeyFrame(1, 1, ease);
            animation = compositor.CreateAnimationGroup();
            animation.Add(slide);
            animation.Add(fade);
        }
        target.StartAnimation(animation);
    }
}

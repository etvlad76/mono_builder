using Engine.Core.Maths;
using Engine.Runtime.Graphics;

namespace Engine.Runtime.Scenes;

/// <summary>
/// A state that draws world-space content (tiles, actors) through the camera transform.
/// </summary>
public interface IDrawableState
{
    /// <summary>Camera for this state's world pass. Gameplay leaves it at the identity.</summary>
    Camera2D Camera => Camera2D.Identity;

    void Draw(SpriteRenderer renderer, float alpha);
}

/// <summary>
/// A state that draws screen-space UI after the world pass: panels, HUD, menus.
/// Split from <see cref="IDrawableState"/> so UI never inherits the editor's pan and zoom.
/// </summary>
public interface IScreenDrawableState
{
    void DrawScreen(SpriteRenderer renderer);
}

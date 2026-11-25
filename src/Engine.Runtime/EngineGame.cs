using Engine.Core.Audio;
using Engine.Core.Input;
using Engine.Core.Maths;
using Engine.Core.Skin;
using Engine.Core.States;
using Engine.Core.Time;
using Engine.Runtime.Audio;
using Engine.Runtime.Editor;
using Engine.Runtime.Graphics;
using Engine.Runtime.Input;
using Engine.Runtime.Scenes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Engine.Runtime;

/// <summary>
/// The platform shell. It owns the window, the sprite batch, texture loading and input capture,
/// and it drives the pure-C# state stack with a fixed-step clock.
/// <para>
/// Rendering runs at the monitor's rate; simulation runs at <see cref="FixedStepClock.StepSeconds"/>.
/// The renderer interpolates actor positions with the clock's alpha, so gameplay speed is
/// identical on a 60 Hz and a 165 Hz display.
/// </para>
/// <para>
/// Drawing happens in two passes: world content through the active state's camera, then
/// screen-space UI with no transform, so editor chrome never inherits pan and zoom.
/// </para>
/// </summary>
public sealed class EngineGame : Game
{
    private readonly GraphicsDeviceManager _graphics;
    private readonly StateStack _states = new();
    private readonly FixedStepClock _clock = new();

    private SpriteBatch? _spriteBatch;
    private TextureCache? _textures;
    private SkinLibrary? _skins;
    private SpriteRenderer? _renderer;
    private KeyboardInputSource? _input;
    private EditorSession? _session;
    private MonoGameAudioBackend? _audioBackend;
    private AudioDirector? _audio;

    public EngineGame()
    {
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = 960,
            PreferredBackBufferHeight = 576,
            SynchronizeWithVerticalRetrace = true,
        };

        // The fixed-step clock owns simulation timing, not MonoGame's own step.
        IsFixedTimeStep = false;
        IsMouseVisible = true;
        Window.Title = "MonoBuilder - Editor";
    }

    /// <summary>
    /// When set, the game writes the procedural placeholder skins to this directory and exits.
    /// Lets the template art be regenerated from code without a running scene.
    /// </summary>
    public static string? DumpSkinsDirectory { get; set; }

    protected override void Initialize()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _textures = new TextureCache(GraphicsDevice, Path.Combine(AppContext.BaseDirectory, "Assets"));
        _skins = new SkinLibrary(GraphicsDevice, _textures);

        if (!string.IsNullOrEmpty(DumpSkinsDirectory))
        {
            DumpSkins(DumpSkinsDirectory);
            Exit();
            return;
        }

        _renderer = new SpriteRenderer(_spriteBatch, _skins);
        _audioBackend = new MonoGameAudioBackend(Path.Combine(AppContext.BaseDirectory, "Assets"));
        _audio = new AudioDirector(_audioBackend);
        _input = new KeyboardInputSource();
        Window.TextInput += (_, e) => _input?.PushText(e.Character);

        _session = EditorSession.LoadOrCreate(_skins.Exists);
        _session.Viewport = new Vec2(GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height);

        _states.Push(new EditorScene(_session, _states, _input, _audio));
        _states.ApplyPending(FrameTime.Zero);

        base.Initialize();
    }

    protected override void Update(GameTime gameTime)
    {
        // Dump mode returns from Initialize before the scene and input exist, and one more
        // Update can still run before Exit() takes effect.
        if (_input is null || _renderer is null)
        {
            base.Update(gameTime);
            return;
        }

        _clock.Advance(gameTime.ElapsedGameTime.TotalSeconds, time =>
        {
            _input.Poll();
            _states.Update(time);
        });

        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(12, 14, 20));

        if (_spriteBatch is null || _renderer is null || _session is null)
        {
            base.Draw(gameTime);
            return;
        }

        // The editor converts pointer positions with this, and Update runs before Draw.
        _session.Viewport = new Vec2(GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height);

        var chain = _states.BuildDrawChain();
        var alpha = (float)_clock.Alpha;

        var camera = Camera2D.Identity;
        foreach (var state in chain)
        {
            if (state is IDrawableState drawable)
            {
                camera = drawable.Camera;
            }
        }

        _renderer.Camera = camera;

        _spriteBatch.Begin(
            blendState: BlendState.NonPremultiplied,
            samplerState: SamplerState.PointClamp,
            transformMatrix: _renderer.WorldTransform);

        foreach (var state in chain)
        {
            if (state is IDrawableState drawable)
            {
                drawable.Draw(_renderer, alpha);
            }
        }

        _spriteBatch.End();

        _spriteBatch.Begin(blendState: BlendState.NonPremultiplied, samplerState: SamplerState.PointClamp);

        foreach (var state in chain)
        {
            if (state is IScreenDrawableState screen)
            {
                screen.DrawScreen(_renderer);
            }
        }

        _spriteBatch.End();

        base.Draw(gameTime);
    }

    protected override void UnloadContent()
    {
        _audio?.Dispose();
        _audioBackend?.Dispose();
        _renderer?.Dispose();
        _skins?.Dispose();
        _textures?.Dispose();
        _spriteBatch?.Dispose();
        base.UnloadContent();
    }

    private void DumpSkins(string directory)
    {
        Directory.CreateDirectory(directory);

        var skins = new (string Name, SkinPalette Palette, SkinBodyStyle Style)[]
        {
            ("template", SkinPalette.Default, SkinBodyStyle.Humanoid),
            ("slime", SkinPalette.FromSeed("slime", SkinBodyStyle.Blob), SkinBodyStyle.Blob),
            ("crate", SkinPalette.FromSeed("crate", SkinBodyStyle.Box), SkinBodyStyle.Box),
        };

        foreach (var skin in skins)
        {
            var image = ProceduralSkinGenerator.Generate(skin.Palette, skin.Style);
            using var texture = SkinLibrary.CreateTexture(GraphicsDevice, image);

            var path = Path.Combine(directory, skin.Name + ".png");
            using var stream = File.Create(path);
            texture.SaveAsPng(stream, texture.Width, texture.Height);
            Console.WriteLine($"wrote {path}");
        }
    }
}

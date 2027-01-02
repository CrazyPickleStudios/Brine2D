# Changelog

All notable changes to Brine2D are documented here.  
Format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

---

## [Unreleased]

### Added

- **Spawnables.** Mark a static method `[Spawnable("goblin")]` and create that entity with
  `World.Spawn(Spawnables.Goblin)`. Saves record the name, so loading runs the method again and then applies the saved
  values, which brings back textures, behaviors and anything else a save cannot hold. `SpawnableRegistry.Add` adds
  names at run time.
- **`Tilemap.SpawnObjects`.** Spawns an entity for each Tiled object whose type (class) is a spawnable name, at the
  object's position and rotation. Custom properties named `Component.Property`
  set values on the entity's components. Objects also fill in an empty physics shape, sprite, or patrol path.
- **More of Tiled.** Classes and properties set on a tile apply to its tile objects, object templates (`.tj`) are
  followed, and `TiledTypes.Export` lists your spawnables and their properties inside Tiled.
- **Bodies made of several shapes** (sub-shapes or chains) no longer report extra collision or trigger enters, or
  an exit while another of their shapes is still touching.
- **`EntityReference`.** A component property that links to another entity and survives saving and loading a world.
- **`EntitySerializer` works in trimmed and AOT games.** The save and load code for each component class is now
  generated when you build, with nothing to register, and the file format is unchanged. The build warns (`BRINE001`,
  `BRINE002`) about a property or component it cannot handle; those are still saved with reflection. Read-only
  component properties are no longer written, as they were never read back.
- **`ParticleForceRegistry`.** Register your own `IParticleForce` types so entity snapshots save them.
- **Trimming and ahead-of-time compilation support.** The engine is now marked `IsAotCompatible`. Trimmed and AOT games
  need to do two things: give `SaveOptions.SerializerOptions` a source-generated `JsonSerializerContext` covering every
  saved type, and register scenes with `AddScene<T>()`, `Add<T>()` or `Add(Type)` rather than `SceneBuilder.AddRange`, which warns
  when trimming. A generic method of your own that forwards a type to `LoadScene<T>`, `AddSystem<T>` or
  `AddBehavior<T>` may get a trim warning until its type parameter has the same `DynamicallyAccessedMembers` annotation.
- **`SceneBuilder.Add(Type)`.** Registers one scene by runtime type, with the same startup validation as `Add<T>()`.
- **`GameApplication.Run<TScene>()`.** A blocking counterpart to `RunAsync<TScene>()` that runs the game on the calling
  thread instead of a new one, with the same scene factory overload. Call it from the main thread, without awaiting
  anything first. macOS and iOS require windows and events on the main thread, so use `Run` there; on those platforms
  it throws if called from another thread.

### Fixed

- **Particle emitters with forces, atlas regions or sub-emitter textures could not be restored from a snapshot.**
  Built-in forces are now saved, on emitters and sub-emitters. Textures and atlas regions are left out; set them again after loading.
- **An animator showing a frame with a texture or `UserData` could be left out of a snapshot,** and made
  `AotEntitySerializer` fail the whole save. `AotEntitySerializer` now logs and skips a component it cannot write.
- **Physics bodies with a shape could not be restored from a snapshot.** `EntitySerializer` dropped the body and
  `AotEntitySerializer` threw. Sub-shapes were not saved at all, and a body with a `ShouldCollide` callback was left out.
  Shapes in older snapshots were written without their geometry, so those bodies load without a shape.
- **`AotEntitySerializer` stopped restoring at the first component it could not read.** It now logs a warning and
  continues, like `EntitySerializer`.
- **Entity snapshots contained the owning entity and world.** Every saved component included its `Entity`, and through
  it the world, which grew save files with the size of the world. Older saves still load.
- **Joints and `KinematicCharacterBody` were left out of snapshots.** Their infinite default limits could not be written
  as JSON.
- **Shaders on Metal (macOS).** The particle, blur and grayscale shaders were compiled to SPIR-V but handed to Metal as
  MSL, and every shader was loaded with an entry point name that Metal output does not contain. Checked by compiling the
  shaders on Windows; not yet run on a Mac.

### Changed

- **Frame limiting uses `SDL_DelayPrecise`** on every platform, replacing the Windows-only `winmm.dll` calls and the
  sleep-then-spin wait.

### Deprecated

- **`AotEntitySerializer` and `ComponentTypeRegistry`.** Use `EntitySerializer`, which now works in trimmed and AOT
  games, needs no registration and reads the same files. Both will be removed in 3.0.
- **`SceneBuilder.AddRange`.** Chain `Add<T>()`, or call `Add(Type)` for each type. It will be removed in 3.0.
- **`GameApplication.RunAsync<TScene>()`.** It still works the same way, but using it now produces a compiler
  warning (CS0618). In most programs `await game.RunAsync<TScene>();` becomes `game.Run<TScene>();`. If your code
  needs to carry on while the game runs, such as a headless test, use `Task.Run(() => game.Run<TScene>())`.

---

## [2.0.0] - 2026-12-31

First stable 2.0 release. It includes everything in the release candidates listed below, starting with the
breaking changes in 2.0.0-rc.1. This section covers what was added after 2.0.0-rc.12.

### Added

- **`GamepadStickDirectionBinding`, `GamepadStickDirection` and `GamepadAxisDirection`.** A stick direction
  (`Left`, `Right`, `Up` or `Down`) as a digital binding. `GamepadStickBinding.IsPressed` cannot tell which way the
  stick was pushed, so a menu that binds `Left` and `Right` actions to one stick saw each push count as both. The
  new binding responds to one direction only, including a flick straight across center. It is backed by the new
  `IInputContext.IsGamepadAxisDirectionPressed` and `IsGamepadAxisDirectionReleased`, which default to false for
  custom contexts.
- **`IInputContext.GamepadPressThreshold`.** How far a stick must be pushed before it counts as a digital press,
  default 0.5. Analog values are unaffected and keep using `GamepadDeadzone`. It is a default interface member, so
  custom contexts keep compiling.
- **`GamepadButtonAxisBinding`.** Binds two gamepad buttons to one axis (-1 to 1), like `KeyAxisBinding` does for
  keys, so an action can be driven by the D-pad as well as a stick and the keyboard. `DPadX()` and `DPadY()` create
  the D-pad bindings. Vertical values follow the sticks, so down is positive. Previously a D-pad button could only
  be bound as a 0 or 1 button, so a movement axis could not use it.

### Changed

- **Default `GamepadDeadzone` raised from 0.15 to 0.2.** 0.15 sat at the edge of resting drift on worn controllers
  and sticks such as the Switch Pro. Set `GamepadDeadzone = 0.15f` to keep the old value.
- **Stick presses now use `GamepadPressThreshold`.** `IsGamepadAxisPressed`, `IsGamepadAxisReleased`,
  `IsGamepadAxisDirectionPressed`, `IsGamepadAxisDirectionReleased` and the `IsDown` of `GamepadAxisBinding`,
  `GamepadStickBinding` and `GamepadStickDirectionBinding` previously fired as soon as the stick left the deadzone,
  so a stick resting slightly off center could move a menu. They now need a push past 0.5. Set
  `GamepadPressThreshold = 0f` to get the old behavior, since the effective threshold is never below the deadzone.
  Triggers still use the deadzone.
- **`Brine2D.Build` 1.2.1.** The package README no longer says the package is unpublished and shows the current
  version. There are no code changes.

### Fixed

- **`Brine2D.Build` 1.2.2: the generated `Assets` file could be stale after assets were copied, deleted or renamed.**
  The generation target only ran when an asset's timestamp was newer than the generated file. Copied files often
  keep their old timestamps, a rename keeps the modified time, and a deletion leaves nothing newer, so the build
  could reuse an old `Brine2D.Assets.generated.cs` and fail with errors about missing constants, despite the header
  promising it rebuilds when files are added, removed or renamed. The target now runs every build and only rewrites
  the file when its content changes, so compilation stays incremental. Fresh clones and CI were not affected.

---

## [2.0.0-rc.12] - 2026-12-30

### Added

- **`IInputContext.GetGamepadButtonLabel(button, gamepadIndex)` and `GamepadButtonLabel`.** `GamepadButton` names
  buttons by position, so `GamepadButton.A` is the bottom face button on every controller. The new method returns
  the label printed on the controller in a slot (`A`, `B`, `X`, `Y`, `Cross`, `Circle`, `Square` or `Triangle`),
  so prompts can say "Press B" to a Switch player and "Press Cross" to a PlayStation player. It returns `Unknown`
  for buttons without a face label and for empty slots. It is a default interface member, so existing
  `IInputContext` implementations still compile.

### Fixed

- **Centered, right-anchored and bottom-anchored labels were placed using last frame's text.** The canvas
  resolved an anchor from `Size`, but an auto-sized `UILabel` or `UIRichTextLabel` only measured its text while
  drawing. Changing the text (for example "Press space to start" to "Paused") drew the new text positioned for the
  old width for one frame, and a new label was placed using a rough per-character estimate on its first frame.
  Containers (`UICanvas`, `UIPanel`, `UIDialog`, `UITabContainer`) now re-measure auto-sized labels before
  resolving their anchor. `UIStackPanel` and `UIGrid` do the same before laying out their children, so a label
  whose text changes no longer leaves its neighbours in the wrong place for a frame, and an anchored stack or
  grid is positioned from its current content instead of the previous frame's size. Fixed-size labels are
  unchanged.
- **A controller plugged in at launch was registered twice.** `InputContext` opened it at startup, then opened it
  again when SDL's added event arrived, so `ConnectedGamepadCount` was too high, a second controller got the wrong
  player index, and unplugging left a phantom controller behind. The added event is now ignored for a device that
  is already registered. As a result, `GamepadConnectedEvent` is raised only for controllers connected while the
  game runs. For ones already connected at startup, use `IsGamepadConnected` and `ConnectedGamepadCount`.

---

## [2.0.0-rc.11] - 2026-12-30

### Fixed

- **Gamepads were never detected.** `SDL3Lifecycle` initialized SDL with Video, Events and Audio but not the
  gamepad subsystem, so SDL reported no connected controllers and sent no connect events. The gamepad subsystem
  is now initialized at startup.

---

## [2.0.0-rc.10] - 2026-12-30

### Added

- **`IUIComponent.Focusable`.** Set it to `false` to keep a control out of Tab and gamepad navigation while it
  stays visible and clickable, which `Enabled = false` does not allow. It defaults to `true` on `UIButton`,
  `UICheckbox`, `UISlider`, `UISpinBox`, `UIRadioButton`, `UIDropdown`, `UITextInput`, `UITextArea`,
  `UIVirtualListBase` (and so its list controls), `UITreeView`, `UITabContainer` and `UIScrollView`. It is a default interface member that
  returns `false`, so existing `IUIComponent` implementations still compile and stay out of navigation as before.
  `UICanvas.SetFocus` returns `false` for a non-focusable component. Clearing it on the control that currently has
  focus does not remove that focus.

---

## [2.0.0-rc.9] - 2026-12-29

### Fixed

- **Worlds with tweens or sub-emitter callbacks lost those components when saved.** `PositionTweenComponent.Easing`
  and `OnComplete`, and the `OnParticleSpawned` and `OnParticleDied` callbacks on `SubEmitterConfig`, are now
  excluded from JSON serialization. Before this, serializing one with a delegate set failed, and the failure was
  logged and the whole component dropped from the snapshot. Reattach the callbacks after restoring a world.
- **`UICanvas` took gamepad and Tab input it had no use for.** `ProcessGamepadInput` reported the D-pad, left
  stick, A and B as consumed whenever a gamepad was connected, and `ProcessKeyboardInput` consumed Tab even with
  nothing to focus, so `UIConsumedGamepad` and `UIConsumedKeyboard` were true in scenes with only a HUD. The
  canvas now consumes these only when they move focus or activate a focused widget, or while a dialog is open.

---

## [2.0.0-rc.8] - 2026-12-29

### Changed

- **SDL natives moved to the stable per-platform packages.** The prerelease `SDL3-CS` 3.5 preview and the
  `SDL3-CS.Native*` packages are replaced by `SDL3-CS` 3.4.20 plus the `SDL3-CS.Windows`, `.Linux` and
  `.MacOS` packages (base, Image, TTF, Mixer and Shadercross). The package no longer depends on any prerelease
  package. The Linux and macOS shadercross packages now bundle the DXC compiler.

### Fixed

- **Texture atlases in headless mode.** `ITextureContext` is now registered when `Headless` is set, so
  `AddTextureAtlasing()` and `AssetManifest.Atlas(...)` resolve instead of throwing "Unable to resolve
  service". The headless atlas builder reads each image's size from its file header and packs a size-only
  texture, so it needs no SDL, no window and no decoded pixels.
- **Headless textures reported a size of 0x0.** Layout code that tiles by `texture.Width` looped forever.
  Headless textures now report the real size read from the image header (PNG, JPEG, GIF, BMP, WebP, QOI and
  TGA), resolved against `AssetOptions.BasePath`. A missing or unrecognised file reports 1x1, so such loops still
  end. A headless atlas gives an existing file in an unrecognised format a 1x1 region rather than skipping it.

---

## [2.0.0-rc.7] - 2026-12-29

### Added

- **`AssetOptions.BasePath`.** Sets the folder that relative asset paths resolve against. It defaults to
  `AppContext.BaseDirectory`. A relative value is resolved against that folder and an absolute value is used
  as given, so a game can keep its content in a `Content` folder or outside the executable folder. Set it with
  `builder.Configure(options => options.Assets.BasePath = "Content")`.
- **Texture atlases in an `AssetManifest`.** `Atlas("name", b => b.AddFolder("assets/sprites"))` declares an
  `AssetRef<ITextureAtlasCollection>` that is built during `PreloadAsync`, reference counted like the other
  assets and disposed when the last manifest using it unloads. The name is the atlas identity: manifests that
  declare the same name share one atlas, built from the first declaration to load. Requires
  `AddTextureAtlasing()`; without it the preload fails with a message that says so.
- **`LifetimeComponent` and `LifetimeSystem`.** Destroys an entity after `Duration` seconds. The system is a
  default system, so it runs in every scene, and it pauses with the world.
- **`PositionTweenComponent` and `PositionTweenSystem`.** Moves an entity's local position from `From` (or its
  current position) to `To` with easing, delay, loop or ping-pong, `OnComplete` and `DestroyOnComplete`. It
  reuses `UIEasing` and `UITweenLoopMode` and is a default system.
- **`UIImage.FromRegion` and `UIImage.SetRegion`.** Create or retarget a `UIImage` from an `AtlasRegion`, which
  sets the texture and source rectangle, optionally sizing the image to the region.
- **`AudioSystem.PauseSoundsWhenWorldPaused`.** Opt-in; pauses sound effects while `World.IsPaused` is set and
  resumes them afterwards, leaving individually paused tracks and paused buses as they were. Music is
  unaffected.
- **`IAudioPlayer.SuspendSounds` and `ResumeSuspendedSounds`.** Pause the sound effects that are playing and
  later resume only those, so a track you paused with `PauseTrack` or `PauseBus` stays paused. This differs
  from `PauseAllSounds` and `ResumeAllSounds`, which act on every track. `AudioSystem` uses the new pair for
  `PauseSoundsWhenWorldPaused`. Custom `IAudioPlayer` implementations need to add both methods.
- **`AsepriteClipLoader` is registered in dependency injection** (transient), so an injected instance honors
  `AssetOptions.BasePath`. One created with `new` still needs the options passed to its constructor.
- **`ISceneTransition.ShowsOutgoingScene`.** A default interface member (`false`) that lets a transition keep
  the outgoing scene on screen until it has covered it. Existing transitions are unaffected.

### Changed

- **`FadeTransition` now fades the old scene out.** Before, the old scene was dropped the moment a load started
  and the first half of the transition was solid color, so every scene change cut to black and then faded in.
  The old scene now stays on screen, frozen and without input, while the color fades in over the first half;
  the scenes swap while the screen is covered, and the new scene fades in over the second half. Scene
  transitions are now drawn after the UI phase (the scene canvas and `OnRenderUI`), so the UI fades with the
  world instead of staying at full brightness and vanishing at the swap. `OnRenderOverlay` still draws
  beneath the transition.

### Removed

- **`VelocityComponent`.** No system ever applied it, and velocity already exists on physics bodies,
  `KinematicCharacterBody` and particles. For movement without physics, write a `Behavior` (see the README).

### Fixed

- **Asset files with capital letters failed to load on case-sensitive file systems.** The asset loader
  lowercased the whole path and then opened that lowercased path, so `startButton.png` was opened as
  `startbutton.png` on Linux. Only the cache key is lowercased now; the loaders receive the path with its
  original casing, and two requests that differ only in case still share one cache entry. A leading `/` is
  also kept, so absolute Linux paths are no longer turned into relative ones.
- **Relative asset paths depended on the working directory.** `dotnet run --project Game` from another folder
  failed with "asset(s) failed to load", because textures, sounds, music, fonts, tilemaps, Aseprite files
  and texture-atlas inputs were resolved against the current directory. Relative paths now resolve against
  `AppContext.BaseDirectory`, where build-copied assets live, and Tiled tileset images and external
  tilesets follow because they are relative to the map. Rooted paths are used as given. A game that relied
  on loading relative paths from the working directory must now copy its assets to the output folder.
- **`RenderingOptions.FallbackFontPaths` and shader files ignored `BasePath`.** Relative fallback font paths
  and `SDL3ShaderLoader.LoadFromFileAsync` were still resolved against the working directory. They now
  resolve like other assets.

---

## [2.0.0-rc.6] - 2026-12-27

### Fixed

- **`JsonSaveData` accepted keys on Linux and macOS that are invalid on Windows.** Key validation used
  `Path.GetInvalidFileNameChars()`, which only rejects `/` and the null character off Windows, so a key
  such as `bad:name` saved fine on Linux and macOS and then failed when the save folder was copied to a
  Windows machine. Keys are now validated against the Windows rules on every platform: `< > : " / \ | ? *`,
  control characters, trailing dots or spaces, and reserved device names (`CON`, `PRN`, `AUX`, `NUL`,
  `COM1` to `COM9`, `LPT1` to `LPT9`, with or without an extension). Saves are portable between operating
  systems. This is what failed the CI test run on Linux and macOS.

---

## [2.0.0-rc.5] - 2026-12-27

### Added

- **`UIConsumedMouse`, `UIConsumedKeyboard` and `UIConsumedGamepad` on scenes.** They are true when the
  scene's `UICanvas` (or another input layer) took that input this frame, such as a click on a button or a
  press over a blocking panel, so a game can skip its own click handling when the UI already used it instead
  of ignoring clicks over a panel by position. They need no setup and work from `OnUpdate` and
  `OnFixedUpdate`. Without an input layer manager they report the canvas result directly.
- **`UIButton.IsHovered` and `UIButton.IsPressed`.** Public read-only state, so game code can stop an idle
  pulse under the pointer without hit-testing the mouse itself. Both are false while the button is
  disabled, and `ForcePressed` does not change `IsPressed`.

### Changed

- **`InputLayerManager` is registered by default in headless hosts too.** Windowed hosts already registered
  it, so scenes could read it without `UseInputLayers()`; headless hosts now match.
- **`UseInputLayers()` is now optional and no longer registers a second manager.** It only makes sure the
  manager exists, and its documentation points at the new scene properties.

---

## [2.0.0-rc.4] - 2026-12-27

### Added

- **`UIRichTextLabel` box alignment.** Setting `Size` makes the label a fixed box, and `HorizontalAlign` and
  `VerticalAlign` align the markup text inside it without needing `MaxWidth` or `MaxHeight`. Text wraps at
  `MaxWidth`, or at the box width when `MaxWidth` is 0, and is never clipped (`MaxHeight` is ignored in a
  fixed box). Vertical centring uses the capitals like `UILabel`; set `CenterOnCapHeight = false` for the line
  box, which is also the better choice when inline markup changes the text size. A label whose `Size` is
  never set behaves exactly as before. `AutoSize` reports and switches the mode.
- **`UIRichTextLabel` text effects.** `OutlineThickness` and `OutlineColor` join the existing
  `ShadowOffset` and `ShadowColor`.
- **`UIWorldLabel.Alignment`.** `Center` centres the text on the projected point and `Right` ends it there,
  so a name tag no longer needs a hand-measured `ScreenOffset`. The background, border and `Contains`
  follow the aligned text, and wrapped text places its `MaxWidth` block on the point. The default, `Left`,
  is unchanged.
- **`UIWorldLabel` text effects.** `OutlineThickness`, `OutlineColor`, `ShadowOffset` and `ShadowColor`.

---

## [2.0.0-rc.3] - 2026-12-27

### Added

- **`UILabel` alignment.** `TextAlignment` (left, centre, right) and `VerticalAlignment` (top, middle,
  bottom) align the text inside the label's box, so a centred label no longer needs hand-measured
  positions. Vertical centring uses the capitals, like `UIButton`; set `CenterOnCapHeight = false` for the
  line box. Alignment applies once the label has a fixed size: setting `Size` makes it the box, and text
  wraps at `MaxWidth`, or at the box width when `MaxWidth` is 0. A label whose `Size` is never set still
  sizes itself to its text and draws at its position, exactly as before. `AutoSize` reports which mode the
  label is in and switches back.
- **`UIButton.NormalContentOffset`.** Moves the text and icon while the button is idle, hovered or
  disabled, for button art with a raised bottom edge that makes centred text sit low. It pairs with
  `PressedContentOffset`, which replaces it while the button is pressed.
- **`UIButton.IconFlip`.** Mirrors the icon horizontally, vertically or both, so one arrow image serves
  both directions.
- **`UIButton.ForcePressed`.** Draws the button pressed (texture, colour and content offset) from game
  code, so a keyboard or gamepad press can look like a click. It does not raise `OnClick`, mouse input
  does not clear it, and it has no effect on a disabled button.
- **`ISaveData.TrySave`.** Saves like `Save` but returns `false` instead of throwing when the disk write
  fails (full disk, read-only folder, locked file), so a failed save cannot crash the game. An invalid key
  still throws. It is a default interface method, so existing `ISaveData` implementations keep compiling.
  `JsonSaveData` logs a warning on failure.

---

## [2.0.0-rc.2] - 2026-12-26

### Added

- **Atlas regions can be found by their source path.** A texture atlas finds a region by the path the image was added from, as well as by its name, so a `Brine2D.Build` constant like `Assets.Sprites.Hero` works for a loose texture and for `atlas.GetRegion(...)`. Short names are unchanged.
- **Brine2D.Build 1.2.0 generates constants for Tiled maps and tilesets (`.tmj`, `.tsj`) and shaders (`.hlsl`, `.spv`)** in addition to images, audio and fonts.

---

## [2.0.0-rc.1] - 2026-12-26

Release candidate for 2.0.0. Everything below ships in 2.0.0.

### Breaking changes

- **The engine now updates, renders and feeds input to each scene's `UICanvas`.** `SceneManager` calls
  `canvas.Update`, renders the canvas during the UI phase before `OnRenderUI`, and passes it mouse
  and input-layer state. A scene that already does this itself will update and render twice and handle
  mouse clicks twice. Delete that code, or set the obsolete `Brine2DOptions.AutoWireUICanvas` to
  `false` while you migrate. The option is removed in 3.0.
- **Button and label text is centred on the capitals, not the line box.** Fonts that sit high or low in
  the line (Kenney Future, for one) now look centred in a button. Text in existing buttons can move by a
  pixel or two, and a manual nudge you added to compensate will now double up. Set
  `UIButton.CenterOnCapHeight = false` to keep the old placement.
- **`IEntityWorld.IsPaused` is a new member.** Custom `IEntityWorld` implementations must add it.
- **`ISystem.RunsWhenPaused` is a new member.** It has a default, so existing systems compile unchanged.
- **Atlas region names from `AddFolder` include the sub-folder.** `AddFolder(path, recursive: true)` names
  `enemies/slime.png` as `enemies/slime`, not `slime`, so two files with the same name in different
  folders no longer collide. Files directly in the folder keep their plain names. Use `AddTexture(path,
  name)` if you want a different name.
- **Tilesets are padded when loaded.** `TilemapRenderer.TilesetExtrude` defaults to `1`, which repeats
  each tile's edge pixels so scaled or fractional-zoom maps show no seams. Tilesets you padded by hand
  will be padded twice; set `TilesetExtrude` to `0` for those.

### Added

- **World pause.** `IEntityWorld.IsPaused` stops update and fixed-update systems and behaviors without
  touching their `IsEnabled` flags, so unpausing restores exactly what was running. Systems and behaviors
  opt in to running while paused with `RunsWhenPaused` (`AudioSystem` does). Render systems keep drawing.
- **UI text effects.** `UILabel` and `UIButton` have `OutlineThickness`, `OutlineColor`, `ShadowOffset`
  and `ShadowColor`.
- **Icon buttons.** `UIButton.Icon`, `IconSourceRect`, `IconSize`, `IconTint` and `IconSpacing`, and
  `PressedContentOffset`, which moves the label and the icon down together while the button is pressed.
- **Text metrics.** The renderer reports ascent and cap height so UI can centre on the capitals.
- **Sprites from an atlas.** `SpriteComponent.SetRegion(AtlasRegion)` and `SetRegion(atlas, name)` set
  the texture and source rectangle together.
- **Save data.** `ISaveData` (`Save`, `TryLoad`, `Load`, `Exists`, `Delete`) writes JSON files to the
  per-user application data folder, atomically, and returns the default for a missing or corrupt file.
  Configure it with `Brine2DOptions.Saves`.
- **Tiled collection-of-images tilesets.** `.tmj` and `.tsj` tilesets where each tile is its own image
  now load. The renderer packs the images into one texture, or loads them separately when the texture
  loader cannot pack. Images are anchored to the bottom of the tile cell as in Tiled.
  `Tileset.IsImageCollection` and `Tileset.TileImages` expose them.
- **`GameTimer` and `Cooldown`.** Timers you advance from your own update, so they pause with the world.
  `GameTimer` is one-shot or repeating and reports every completed cycle; `Cooldown` gates actions with
  `TryUse()`.
- **Bézier curves.** `BezierCurve` (cubic, quadratic and line) with `GetPoint`, `GetTangent` and
  `GetLength`, and `CurvePath`, which joins curves and moves along them at constant speed
  (`GetPointAtDistance`, `GetTangentAtDistance`).
- **Parallax backgrounds.** `ParallaxBackground` and `ParallaxLayer` draw tiled, scrolling layers with
  per-axis parallax factors, optional auto-scroll, scale, tint and opacity.

### Deprecated

- `Brine2DOptions.AutoWireUICanvas`. Canvas wiring is always on in 2.0; the option is removed in 3.0.

---

## [1.3.1] - 2026-12-26

### Fixed

- **`IRenderer.Width` and `Height` between frames.** With a fixed design resolution and post-processing,
  both reported the window size between frames, so anything created then (a `UICanvas`, a camera, a
  scene loading) was sized wrongly. They now report the design size.
- **`UIButton` drew its grey border over textured buttons.** A button with a nine-slice texture no
  longer gets the 2px border drawn on top of it. Flat-colour buttons are unchanged.
- **`UIButton` focus ring on textured buttons.** The keyboard and gamepad focus ring (`FocusColor`) is
  still drawn when a textured button has focus.
- **Brine2D.Build 1.1.1: generated `Assets` class no longer fails to compile on name clashes.**
  `coin.png` next to `coin.ogg`, `my-sprite.png` next to `my_sprite.png`, a folder next to a file with
  the same name, and a file named like its own folder (error CS0542) now get an extension or numeric
  suffix (`CoinPng`, `CoinOgg`, `MySpritePng2`, `PlayerPng`, `ImagesPng`). Names without a clash are
  unchanged. Folder names with dots (`v1.2`) keep every segment (`V12`) instead of losing the part after
  the dot. See the Brine2D.Build README.

---

## [1.3.0] - 2026-12-26

### Added

- **Full Unicode text rendering.** Text is now shaped and rasterized by SDL_ttf's GPU text engine
  (HarfBuzz and FreeType) instead of a bitmap atlas. Chinese, Japanese, Korean, Cyrillic, accented
  Latin, characters outside the Basic Multilingual Plane, right-to-left scripts (Arabic, Hebrew) and
  Indic scripts with ligatures and joined forms now draw correctly with any font that contains them.
  Lines that mix scripts are split into runs so each is shaped by its own rules.
- **Color emoji** are drawn in color when a color emoji font is available.
- **Font fallback chain.** Characters the primary font lacks (CJK, Arabic, Hebrew, Thai, other
  Indic scripts, symbols, emoji) are drawn from fallback fonts. `RenderingOptions.FallbackFontPaths` lists fonts to bundle or to pick a regional
  CJK variant, and `RenderingOptions.UseSystemFallbackFonts` (default on) appends fonts installed on
  Windows, macOS and Linux. Fallbacks follow `IRenderer.SetDefaultFont` too.
- **Crisp text at every size.** Glyphs are rasterized at the requested size instead of scaling a
  bitmap atlas.
- **Synthetic bold and italic** for `[b]`, `[i]` and `TextStyle` on any font without style faces.
- **Wrapping for CJK text.** Word wrap breaks between Chinese and Japanese characters and keeps
  closing punctuation and opening brackets with their neighbors. Korean and Latin still wrap at
  spaces. Words wider than `MaxWidth` are split instead of overflowing.
- **Real bold, italic and bold italic faces.** Noto Sans Bold, Italic and Bold Italic are embedded
  and used for `[b]`, `[i]`, `[b][i]` and `TextStyle` with the default font, instead of slanting or
  thickening the regular face. Custom fonts can supply their own faces with
  `SDL3Font.SetStyleVariants(bold, italic, boldItalic)`; without them the style is synthesized.
- **Inline IME composition.** `UITextInput` and `UITextArea` draw the in-progress composition
  underlined at the caret, with the caret placed inside it, instead of leaving it to the operating
  system. `IInputContext.ImeComposition` and `ImeCompositionCursor` expose it for custom widgets.
  Set `RenderingOptions.InlineImeComposition` to `false` to let the system draw it. The candidate
  list is still drawn by the system.
- **Language hint.** `RenderingOptions.Language` (a BCP 47 tag such as `ja`, `ko`, `zh-Hans` or
  `zh-Hant`) selects the language used for shaping and puts the matching system CJK font first in
  the fallback chain, so shared Han characters use the regional glyph forms.
- **IME support in `UITextInput` and `UITextArea`.** A focused field tells the platform where the
  caret is through the new `IInputContext.SetTextInputArea` (a default interface member, so existing
  implementations keep compiling), so the system composition and candidate window appears next to
  the text when typing Chinese, Japanese or Korean.
- **Viewport and virtual resolution.** `AddLetterbox` now sets up a first-class fixed game
  resolution. The new `IViewport` service converts positions between window and design space
  (`WindowToDesign`, `DesignToWindow`, `WindowToDesignDelta`, `TryWindowToDesign`) and exposes the
  computed `Layout`. `ViewportScaleMode` (`Fit`, `IntegerFit`, `Stretch`, `Fill`) and
  `ViewportScaleFilter` (`Linear`, `Nearest`, for pixel art) can be set through
  `AddLetterbox(width, height, o => ...)` and changed at runtime on `IViewport`.
  `IInputContext.WindowMousePosition` returns the raw window position and
  `IInputContext.IsMouseInViewport` reports whether the cursor is over the game area instead of a bar.
  `ViewportLayout.Compute` exposes the layout math as a pure function.
- **Overlay render phase.** Scenes can override `OnRenderOverlay` to draw UI, HUD and debug
  overlays after scene post-processing, so effects such as grayscale or blur apply to the game
  but not to the UI. The frame is now scene (`OnRender`), scene post-processing, overlay
  (`OnRenderOverlay`, scene transitions), then presentation. Overlay drawing is in design space
  with `IRenderer.Camera` cleared, matching `IInputContext.MousePosition`.
  `AddGrayscaleEffect` gained an `enabled` parameter so an effect can be registered off and
  toggled at runtime.
- **Native-resolution UI phase.** Scenes can override `OnRenderUI` to draw UI at the window's native
  resolution. It runs after the scaled game image (scene, post-processing and `OnRenderOverlay`) is
  presented, still takes design coordinates and design-space mouse input, and draws over the bars.
  Text is rasterized at the window scale and snapped to output pixels, so UI stays sharp at any window
  size while the game image is scaled. A resize holds the previous text scale until the window has been
  steady for a few frames, so dragging does not rasterize glyphs every frame. Without a fixed design
  resolution the phase is a no-op. New: `SceneBase.OnRenderUI`, `IRenderer.BeginUIPhase()` (default
  implementation, so custom renderers keep compiling) and `ViewportLayout.VisibleDesignBounds`.
  Scene transitions stay in the overlay phase.

### Changed

- **Scissor rectangles are clamped to the design size** under a fixed design resolution (they were
  clamped to the window size). In the UI phase a scissor is mapped to output pixels and clamped to the
  window, so clipping content into the left or top bars is not supported.
- **Letterbox is now the presentation step, not a scene effect.** With a fixed design resolution
  the post-processing chain stays in design resolution and the finished frame, overlay included,
  is scaled into the window last. Previously the letterbox was just the final effect, so anything
  drawn after `ApplyPostProcessing()` landed on the swapchain in window pixels, unscaled and over
  the bars. `LetterboxEffect` and `AddLetterbox` are unchanged for callers; the pipeline excludes
  the effect from the chain and applies it at the end of the frame.
- **Scene transitions render in the overlay phase**, after post-processing, with the camera
  cleared. `FadeTransition` now covers `IRenderer.Width` x `Height` instead of the camera viewport
  (or a hard-coded 1280x720). Custom `ISceneTransition` implementations that read
  `Renderer.Camera` should use `Width` and `Height`.
- Drawing after a manual `ApplyPostProcessing()` call now lands on the post-processed
  design-resolution image under `AddLetterbox`, in design coordinates, instead of the swapchain.
  `EndFrame` applies post-processing itself, with a warning, if it was never called.

- **With a fixed design resolution, mouse input is in design space.** `IInputContext.MousePosition`,
  `MouseDelta`, `MouseMovedEvent` and the mouse button events now report design coordinates, so
  `UICanvas`, `Camera2D.ScreenToWorld` and game code work unchanged at any window size. Without
  `AddLetterbox` they are still window coordinates. `IInputContext.SetTextInputArea` takes design
  coordinates under a fixed resolution and converts them for the platform.
- **`AddLetterbox` enables post-processing** and no longer needs `AddPostProcessing()` first.
  Previously the effect did nothing unless `PostProcessingOptions.Enabled` was also set.
- **`IRenderer.Width` and `Height` report the design size** under a fixed design resolution
  instead of the window size.
- `UICanvas.AutoResizeToWindow` keeps the design size under a fixed design resolution.
- **The built-in default font is now Noto Sans Regular** (SIL OFL) instead of Roboto. It covers
  Latin, Greek and Cyrillic with far more accented and symbol glyphs. With the three embedded style
  faces the package is about 2 MB larger.
- **`TextRenderOptions.Font` and `TextRun.Font` are now honored** when drawing and measuring.
- **`UITextInput` and `UITextArea` edit whole characters.** Arrow keys, Backspace, Delete, click
  placement, selection, undo and password masking treat emoji, surrogate pairs and letters with
  combining marks as one unit. `MaxLength` now counts those units instead of UTF-16 code units, and
  `CharacterFilter` accepts a character only when it accepts every code unit in it.
- Linux and macOS need the system HarfBuzz and FreeType libraries for shaping.
- **Text drawing and measuring no longer allocate per call** for plain text. Layout storage is reused,
  so drawing 120 unchanged labels went from about 67 KB to zero bytes per frame. The shaped-text cache
  evicts through a least-recently-used list instead of rebuilding and sorting its contents every frame,
  which removes most of the cost of a constant flow of new strings (live counters, timers).

### Deprecated

- `FontAtlas` and `FontGlyph` are obsolete. The engine no longer uses font atlases and the types
  will be removed in a future release.

### Fixed

- **`TextRenderOptions.OutlineThickness` and `OutlineColor` had no effect.** Outlines now draw
  around text, including shadows and markup runs.
- **Non-ASCII characters were not rendered or measured** by `DrawText`, `MeasureText` and text runs.
- **The default font could fail to load** when another renderer or game instance already held the
  extracted font file open.
- **`RenderingOptions.PreferredGPUDriver = GPUDriver.D3D12` always failed** with "SDL_HINT_GPU_DRIVER
  d3d12 unsupported". SDL's name for the driver is `direct3d12`. Auto selection was not affected.
- **`KinematicCharacterSystem` movement depended on `EnableDebugLogging`.** The wall pre-deflection
  ran only inside a log argument. It now always runs, and the log format arguments match.
- **A `KinematicCharacterBody` overlapping the floor by 2px or more fell through it.** Shape casts
  ignore shapes they start inside, so the character is now pushed out along the shortest axis before
  moving. `KinematicCharacterBody.MaxDepenetration` (default 16px, 0 disables) bounds the push.
- **Setting a kinematic body's `TransformComponent` position very far away left the body behind.**
  When the derived velocity exceeds Box2D's maximum linear speed the body is now placed directly.
  `PhysicsWorld.MaxLinearSpeed` exposes the cap.
- **The animator overwrote `SpriteComponent.Offset`.** `Offset` is now user-owned. Per-frame
  `SpriteFrame.DrawOffset` goes to the new `SpriteComponent.FrameOffset`, and both are added at draw time.
- **`Box2DDebugDrawSystem` applied the camera twice** when the renderer already had a camera. The
  `Camera` property is now only used when the renderer has none.

### Known limitations

- Bidirectional reordering is applied within one text run, not across `[color]`/`[size]` run
  boundaries. It is also simplified: there are no nested embedding levels or bracket pairing.
- Color emoji edges can show a faint dark fringe because the glyph bitmaps are premultiplied.
- The IME candidate list is drawn by the operating system.
- `UITextInput` and `UITextArea` word movement (Ctrl+Arrow) breaks at whitespace only, and the caret
  follows logical order rather than visual order in right-to-left text.
- On Windows, an uncapped windowed run (`VSync = false`, `TargetFPS = 0`) blocks for about 3 to 4 ms
  once per display refresh because the compositor consumes one frame per refresh. Fullscreen does
  not do this, and neither does a windowed run with VSync or a frame cap. This is presentation
  back-pressure rather than engine cost, but it shows up as spikes in uncapped benchmarks.

---

## [1.2.0] - 2026-12-19

### Added

- **Fluent UI helpers** (`Brine2D.UI.Fluent`). Chainable extensions over the existing components:
  `Named`, `At`, `Sized`, `Visible`/`Hidden`, `Enabled`/`Disabled`, `WithZOrder`, `WithTabIndex`,
  `WithTooltip`, `AnchorTo`, `With`/`AddChild` on `UIPanel`, `UIStackPanel`, `UIGrid` and `UICanvas`,
  and leaf helpers for `UIImage`, `UILabel` and `UIProgressBar`. `PinAnchor` and `PinTrailingEdge`
  keep a resized component's leading or trailing edge fixed, for example a draining stat bar.
- **`UIAnchorResolver` is public**, with `ComputePinnedLeadingEdgeOffset` and
  `ComputePinnedTrailingEdgeOffset` for the same edge-pinning calculation.
- **`ShapeComponent.Layer` and `OrderInLayer`**, mirroring `SpriteComponent`.
- **`UIScrollView.AddChildren`** adds many children with a single content-bounds recalculation.

### Changed

- **`ShapeRenderSystem` is registered by default** with the other built-in rendering systems.
- **`UIScrollView.AutoFitContent` now defaults to `true`**, so content bounds follow added and
  removed children. Set it to `false` to size `ContentWidth` and `ContentHeight` manually.
- **`UITextInput.MaskChar` now defaults to `'*'`.** The font atlas only contains ASCII glyphs, so
  the previous `'●'` rendered as a missing glyph.
- **Tab order follows the order widgets were added** when `TabIndex` values are tied. It was the
  reverse of render order. Explicit `TabIndex` values still take priority.
- **`IUIComponent.Name` is now `{ get; set; }`** instead of a read-only default member. Custom
  `IUIComponent` implementations must add a setter.
- **`EntityWorld.Clear()` and `Dispose()` dispose systems before tearing down entities**, so systems
  release their cached queries before the leaked-query check runs.
- **`TextureAtlasBuilder` takes an `IMainThreadDispatcher`** as a constructor parameter. It is
  resolved automatically when the builder comes from DI. `BuildAsync` now throws if two textures
  share a name; pass a unique name to `AddTexture`.

### Fixed

- **Native crash when `PhysicsWorld` instances are created or disposed on several threads at once.**
  Box2D 3.1 claims and releases worlds in a global table without locking, so concurrent creation or
  disposal could hand two worlds the same slot and corrupt a live one. Creation and disposal are now
  serialized. This also fixes random test-host crashes when test classes ran in parallel.

- **Native crash with continuous collision enabled.** `PhysicsWorld` unregistered Box2D's pre-solve
  callback whenever no one-way platform or `PreSolveFilter` was active, but every shape is created
  with pre-solve events enabled and Box2D calls the callback during continuous collision without a
  null check. A fast body touching a static body crashed the process. A pass-through callback is now
  always installed, so `ContinuousEnabled = false` is no longer needed as a workaround.
- **Kinematic `Teleport` left the body one step off its transform.** Kinematic velocity is derived
  from transform movement, and the velocity from before the teleport carried the body one step past
  the target, where it stayed. Velocity is now zeroed on the teleport step.
- **Texture atlas darkened semi-transparent sprites.** `TextureAtlasBuilder` copied each image onto
  the transparent atlas canvas with alpha blending, which multiplied color by alpha and stored the
  result as straight alpha. Soft-edged art such as glows, smoke and shields came out too dark and
  too faint. Pixels are now copied verbatim.
- **Texture atlas packed the wrong picture for same-named files.** Regions were matched to their
  images by name, so two files named `icon.png` in different folders both got the first image. Each
  region now keeps its own image, and duplicate names are rejected with an error naming both files.
- **Texture atlas packed images larger than the maximum size.** The height limit was only checked
  when starting a new row, so an oversized image in the first row, or one wider than the maximum,
  was packed anyway. Oversized images now throw before any atlas is built.
- **Texture atlas uploaded its GPU texture on whatever thread resumed after loading.** It now
  uploads on the main thread, like `SDL3TextureLoader`.
- **`UIImage` squashed atlas regions.** With `MaintainAspectRatio` on, the aspect ratio came from the
  whole texture instead of `SourceRect`, so a region cut from a non-square atlas rendered as a thin
  line. Aspect and scale now both use the source rectangle.
- **Render systems added during `OnEnter` drew in the wrong order during a scene fade.** `Render`
  ran before the first `Update` had committed the pending systems, marked the list as sorted, and
  the late arrivals were appended at the end, so a background system could paint over sprites. The
  list is now re-sorted when pending render systems are committed.
- **Batched draw calls used the wrong camera.** The view-projection matrix was read when the batch
  flushed, so draws queued under one camera were drawn with whichever camera was active at flush
  time. The matrix is now captured per draw call, and changing `Renderer.Camera` flushes the open
  batch. A scene's main camera is also assigned to the renderer when it is registered.
- **Cached entity queries leaked** from `AISystem`, `AnimationSystem`, `AudioSystem`,
  `PlayerControllerSystem`, `BuoyancySystem`, `KinematicCharacterSystem`, `ParticleSystem`,
  `SpriteRenderingSystem` and `TilemapSystem`. Each now disposes its query.
- **`AnimationSystem` kept a stale texture** when a frame switched `TexturePath` and no preloaded
  texture was supplied. The sprite's texture is now cleared so the new path is loaded.
- **`ShapeRenderSystem` draw order was not deterministic.** Shapes are now sorted by `Layer`,
  `OrderInLayer`, then entity id.
- **`UITextInput` backspace moved the caret too far.** The `Text` setter already clamped the caret,
  and the extra decrement then moved it one position too far left.

---

## [1.0.0] - 2026-07-09

First stable release.

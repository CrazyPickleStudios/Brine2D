# Changelog

All notable changes to Brine2D are documented here.  
Format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

---

## [1.2.1] - 2026

### Fixed

- **macOS test failure in `TextureAtlasBuilderTests`.** SDL_image decodes PNGs through ImageIO on
  macOS, which premultiplies alpha, so a semi-transparent colour came back off by one. The test now
  compares the atlas pixel with the decoded source pixel. No library code changed; 1.2.1 contains
  the same engine code as 1.2.0.

---

## [1.2.0] - 2026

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

## [1.0.0] — 2026

First stable release.

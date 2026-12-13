# Shaders: Architecture

How the Shaders package is built, for anyone changing its code. For what
each shader does and its properties, read [index.md](index.md); this
document doesn't repeat it.

Shaders is a library of **Built-in Render Pipeline** shaders (every one is
`CGPROGRAM`, and the screen effects are driven by `OnRenderImage`, which URP
and HDRP never call) plus the Editor inspectors that drive them and four
small camera components. It has no dependency on any other
`com.yontalane.*` package. What matters most when changing it: the **keyword
names** that tie each inspector to its shader, the property names the
components set by string, and the known issues at the end.

## At a glance

| | |
|---|---|
| Package | `com.yontalane.shaders` (declares `com.unity.2d.sprite` 1.0.0) |
| Runtime assembly | `Yontalane.Shaders.Runtime` (`Runtime/`), root namespace `Yontalane.Shaders`, no references, all platforms |
| Editor assembly | `Yontalane.Shaders.Editor` (`Editor/`), root namespace `YontalaneEditor.Shaders`, Editor only; references the runtime assembly and `Unity.2D.Sprite.Editor` |
| Shaders | Nine, in `Runtime/Shaders/` (table below), plus `BlendModes.cginc` |
| Materials | `Runtime/Materials/`: 5 sprite blend-mode presets and 25 tint blend-mode presets, all on `Yontalane/Sprite` |
| Samples | `Samples~/ShadersDemo`, `ScreenDemo` (two scenes) and `WaterDemo`: scenes, materials, textures and, for Water, a model; no scripts |
| Unity | 2021.3 (10f1) or later |

**Dependency note.** `com.unity.2d.sprite` is declared because the Editor
assembly references `Unity.2D.Sprite.Editor`; no Editor file uses it. The
runtime code uses nothing outside `UnityEngine`.

| Shader | Kind | Found as | Driven by |
|---|---|---|---|
| `Sprites-Base.shader` | sprite (unlit, transparent) | `Yontalane/Sprite` | `SpriteBaseGUI` |
| `Surface-Base.shader` | surface (Standard) | `Yontalane/Surface` | `SurfaceBaseGUI` |
| `Retone.shader` | object, screen-space textures | `Yontalane/Retone` | `RetoneGUI` |
| `Water.shader` | surface (Standard, alpha) | `Yontalane/Water` | `WaterGUI` |
| `Screen-Fade/Fog/Pixelate/Outline.shader` | image effect | `Hidden/Yontalane/Screen/<Name>` | `Fade`, `Fog`, `Pixelate`, `Outline` components |
| `Screen-Retone.shader` | image effect | `Hidden/Yontalane/Screen/Retone` | `ScreenEffect` with a hand-made material; `RetoneBaseGUI` |

**Conventions.**

- Editor classes are `internal`, in namespace `YontalaneEditor.Shaders` (file
  `SpritesBaseGUI.cs` holds class `SpriteBaseGUI`).
- A shader names its inspector as a string, `CustomEditor
  "YontalaneEditor.Shaders.<Class>"`. Renaming the class or namespace
  doesn't break the build; the material silently falls back to Unity's
  default inspector.
- Runtime components carry `[RequireComponent(typeof(Camera))]`,
  `[ExecuteAlways]` and `[AddComponentMenu("Yontalane/Shaders/...")]`; the
  four subclasses add `[DisallowMultipleComponent]`.
- `Yontalane.Shaders.Outline` shares its name with `UnityEngine.UI.Outline`:
  a file with both namespaces imported must qualify it.
- `CHANGELOG.md` is in the older `## 1.0.20 - 2022.07.25` style with bold
  `**Added**` headings, not the bracketed style newer packages use.

## Who depends on what

Nothing else in this repository uses Shaders: a search of `Packages/` and
`Assets/` for `Yontalane.Shaders` and `com.yontalane.shaders` finds only the
package itself and `packages-lock.json`. Repeat it
before changing a public member. Games use the components and the shader
names, and what scenes and materials hold is a contract:

- **Shader names** (`Yontalane/Sprite`, `Hidden/Yontalane/Screen/Fog`, ...),
  by GUID in materials and scenes, by string in `Shader.Find` code.
- **Property names.** The components set `_Dark`, `_Sat`, `_Start`, `_End`,
  `_Color`, `_Amount`, `_Cutoff`, `_NormalMultiplier`, `_NormalBias`,
  `_DepthMultiplier`, `_DepthBias` by string; a rename in a shader makes the
  component's `SetFloat` do nothing, with no error.
- **Keyword names** (next section), stored in every saved material.
- **Serialized fields** `m_config`, `m_depthTextureMode`, `m_darken`, ...:
  scenes hold them.

## How it fits together

Two separate paths, which share nothing but `Runtime/Shaders/`:

**Materials** (sprite, surface, object Retone, Water):

1. A material uses the shader. Its inspector is the shader's `ShaderGUI`.
2. Each optional feature is a `shader_feature` keyword. The inspector turns
   a feature on by writing **both** a float property (`_UseStroke`) and a
   keyword (`_USE_STROKE`) into the material, through
   `ShaderGUIUtility.SectionHeaderToggle`.
3. The shader's `#if (_USE_STROKE)` blocks compile in or out. The property
   floats are for the inspector; **the shader reads only keywords**.

**Screen effects** (the four components, and `ScreenEffect` with any
material):

1. A `ScreenEffect` on a camera holds a `ScreenEffectConfig` (a shader or a
   material) and a `DepthTextureMode`.
2. `OnRenderImage` gets the material, lets the subclass push its fields into
   it (`UpdateMaterial`), and `Graphics.Blit`s the camera image through it.
3. The shader's vertex stage is the stock `appdata_img` vertex, flipping `y`
   when `_MainTex_TexelSize.y < 0`.

## Keywords

The one thing every inspector and shader must agree on. A keyword that the
shader doesn't declare is ignored; one the inspector never writes leaves the
feature off.

| Shader | Keywords | Written by |
|---|---|---|
| Sprite | `_TINTBLENDMODE_<MODE>` (25 modes; Normal is none), `_USE_STROKE`, `_USE_COLORREPLACE`, `_USE_DUOCHROME`, `PIXELSNAP_ON`, `ETC1_EXTERNAL_ALPHA` | `SpriteBaseGUI`; Unity's `[KeywordEnum]` drawer |
| Surface | `_USE_OUTLINE` | `SurfaceBaseGUI` |
| Retone, Screen Retone | `_SOURCE_R/G/B/A/RGB`, `_BLEND_MODE_NORMAL/MULTIPLY/ADD`, `_TONE_COUNT_2/3/5/7/9`, `_USE_POST`; object Retone also `_USE_OUTLINE` | `RetoneBaseGUI`, `RetoneGUI` |
| Water | `_USE_MAIN`, `_USE_FOAM`, `_USE_FOAM_ANIM_TEX`, `_USE_FOG`, `_USE_CAUSTICS`, `_USE_HEIGHT` | `WaterGUI` |

- **Setting a float from script does not change the keyword** (probed: a
  new Sprite material set to `_TintBlendMode` 22 still had
  `_TINTBLENDMODE_MULTIPLY`). The same goes for `_MaterialBlendMode`, which
  isn't a keyword at all: it only labels the choice. Code that switches a
  mode at run time must call `EnableKeyword`/`DisableKeyword`, and for the
  sprite material set `_BlendOp`, `_SrcBlend` and `_DstBlend` too.
- **`shader_feature`, not `multi_compile`:** a build strips every variant no
  saved material uses. A keyword enabled only by script at run time fails in
  a build when no material has it.
- **Defaults of a keyword group declared with no `_` first** (`_SOURCE_*`,
  `_TONE_COUNT_*`): by Unity's rule for such a group, its first keyword is on
  when none is set, which matches the floats' defaults ("R", "2 tones").
  `_BLEND_MODE_*` and `_USE_*` start with `_`, so none means off.
- **A stale name is harmless to the build and silent.** The sample
  materials still carry `_USESTROKE_ON`, `_USECOLORREPLACE_ON` and
  `_USEDUOCHROME_ON`, which nothing declares. They loaded with
  `_USE_STROKE` and the like enabled as well (probed, Unity 6000.3.11);
  where that came from wasn't traced, so don't rely on it in other Unity
  versions.

## Sprite

Files: `Runtime/Shaders/Sprites-Base.shader`, `BlendModes.cginc`,
`Editor/SpritesBaseGUI.cs`, `Runtime/Materials/`.

- **Built on Unity's sprite include.** `#include "UnitySprites.cginc"` takes
  `SpriteVert`, `SampleSpriteTexture` and `v2f` from whichever Editor
  version is open; the package doesn't ship a copy. `IN.color` is
  `vertexColor * _Color * _RendererColor`, so it includes the
  `SpriteRenderer`'s color.
- **Two separate blend choices.** *Sprite Blend Mode* (`_MaterialBlendMode`)
  is how the sprite composites with what's behind it, done by GPU blend
  state: the GUI maps the choice to `_BlendOp`/`_SrcBlend`/`_DstBlend` and the
  shader's `BlendOp [_BlendOp] Blend [_SrcBlend] [_DstBlend]` reads them.
  *Tint Blend Mode* (`_TintBlendMode`) is how `_Color` combines with the
  sprite's own pixels, done in the fragment shader by one of the
  `Blend*` functions in `BlendModes.cginc`.
- **`Frag` order:** sample, Duochrome, tint (`AdjustColor`), premultiply
  (`c.rgb *= c.a`), then Stroke, then Color Replace. So Color Replace and
  Stroke see the **tinted, premultiplied** color, and a replaced pixel's rgb
  is written unpremultiplied.
- **Tint alpha is a switch.** `AdjustColor` runs only when `c.a != 0` and
  `IN.color.a != 0`. It blends at a fixed amount of 1, so alpha doesn't
  scale the tint; it multiplies the sprite's alpha (`c.a *= IN.color.a`). A
  new material's `_Color` is `(1, 1, 1, 0)`: no tint.
- **Stroke** samples the four axis neighbors, `_StrokeWidth` texels away,
  and draws where the pixel's alpha is below half the tint alpha and a
  neighbor's is above it. The sample's UVs clamp to the whole texture, not
  the sprite's rect, so in an atlas a neighbor can be another sprite. It
  can't draw outside the sprite's quad (the sprite needs transparent
  padding).
- **Duochrome** reads only the red channel.
- **`BlendModes.cginc`** is the Photoshop blend set (Chilliant's RGB/HSV/HSL
  conversions, then one `Blend<Mode>(a, b, amount)` per mode). `AdjustColor`
  is chosen by an `#if/#elif` chain in `Sprites-Base.shader`, in the order
  Darken, Multiply, ..., Luminosity, then Normal: **when two tint keywords
  are on, the earlier one in that chain wins.**
- **Keywords are written twice.** `[KeywordEnum]` on `_TintBlendMode` makes
  Unity's own drawer set the `_TINTBLENDMODE_*` keywords, and `SpriteBaseGUI`
  then rewrites them from a hand list (`RemoveAllTintBlendModes`, plus a
  `switch` of 25 cases). Both must stay in step with the shader's pragmas
  and `KeywordEnum` list. The presets store the drawer's keywords
  (`_TINTBLENDMODE_NORMAL` and `_ADDITIVE` appear in some, matching nothing).
- **The shader sets `CanUseSpriteAtlas`**, so sprites may be packed into an
  atlas; Stroke's neighbor reads then see the atlas (above).

## Surface and outlines

Files: `Surface-Base.shader`, `Editor/SurfaceBaseGUI.cs`; the object Retone's
second pass is the same technique.

- A Standard surface shader (`surf`, `fullforwardshadows`) plus a second
  `Pass` named `Outline`, an inverted hull: `Cull Front`, each vertex pushed
  along its normal **in clip space**, so the width is in pixels
  (`_OutlineWidth`) at any distance. `_OutlineColor.a` multiplies the width,
  so alpha 0 means no outline and alpha scales it; it isn't transparency
  (the pass has no blend).
- Hard-edged meshes (split normals) open gaps in the hull.
- **Off state differs.** Surface's off variant emits a degenerate vertex
  (`float4(0,0,0,0)`), so nothing is drawn. Retone's off variant draws the
  object's back faces (transparent black, depth-tested) instead: an extra
  draw per object, normally hidden behind the front faces.

## Retone

Files: `Retone.shader` (object), `Screen-Retone.shader`,
`Editor/RetoneBaseGUI.cs`, `RetoneGUI.cs`. The two shaders are one program
with different front ends; a change to one almost always belongs in both
(the 2/3/5/7/9-tone branches are copied between them).

- **What it does.** Pick a number `test` from the pixel's color (one
  channel, or the average of RGB), pick one of up to nine tone textures by
  comparing `test` against ascending cutoffs, and draw that texture in
  screen space, optionally blended with the original (`_BLEND_MODE_*`),
  then a post tint (`_USE_POST`).
- **Tone sets.** `_TONE_COUNT_N` selects which of `_Tone00`..`_Tone08` exist:
  2 = 00, 08; 3 = 00, 04, 08; 5 = 00, 03, 04, 05, 08; 7 = 00, 02-06, 08;
  9 = all. The test runs from `_Tone08_Min` down, strict `>`, and `_Tone00`
  is the fallback with no cutoff. A set declares only its own samplers and
  cutoffs, so a texture assigned to a tone the set doesn't use does nothing.
- **Screen-space tiling.** A tone's UV is `screenUV * (_ScreenParams.xy /
  toneTexelSize.zw) / _PixelScale`: one texel per screen pixel, divided by
  `_PixelScale`. It isn't tied to the object, so the pattern stays still as
  the object moves.
- **Object version** lights the color first: `c *= nl * _LightColor0` per
  vertex from the main directional light only (no ambient, shadows or other
  lights), so an unlit object picks the darkest tone. Both passes are
  `ForwardBase` (the SubShader's `LightMode` applies to each pass; probed).
- **The Screen Retone has no component of its own.** Use `ScreenEffect`
  with a material (the Tone Demo scene does). `ScreenEffect`'s Shader mode
  creates a hidden material you can't edit, so it can't set the tone
  textures.
- **Inspector floats** `_SourceChannel`, `_BlendMode`, `_ToneCount` are
  the GUI's own state; the shader reads the keywords.

## Water

Files: `Water.shader`, `Editor/WaterGUI.cs`.

- A transparent Standard surface shader (`alpha`, `ZWrite Off`,
  `ForceNoShadowCasting`) whose `Input` struct, samplers and `surf` all
  change with the `_USE_*` keywords: each optional feature is compiled in
  separately, not branched at run time. `_USE_MAIN` gates the albedo
  texture, smoothness and metallic.
- **Foam and Fog both read `_CameraDepthTexture`.** They compare the scene
  depth behind the water with the water's own eye depth
  (`screenPos.w`), scaled by `_DepthTest`: that is "depth below the
  surface". Nothing in the package asks the camera for a depth texture, so
  a scene needs a camera with `depthTextureMode` including `Depth` (a
  `ScreenEffect` on the camera with that mode set does it) or a light that
  makes Unity render one. The Water sample scene uses none of the package's
  components; how it gets its depth wasn't checked.
- **With both on**, foam is drawn where the depth is under the foam cutoff
  and fog elsewhere; the foam cutoff pulses with `_SinTime.w`
  (0.75 to 1 of `_FoamCutoff`).
- **The final lines** of `surf` whiten and opaque the result toward
  the shore for Foam or Fog (`lerp(1, o.Albedo, lerp(depthTest, 1, 0.5))`),
  so shallow water is always partly white.
- **Height** moves vertices along their normals with two scrolling samples of
  `_HeightTex` multiplied together; the vertex function only does so with
  `_USE_HEIGHT`, and it samples in object space, so a scaled mesh changes the
  pattern's size.
- **Caustics** are three scrolling samples of one texture multiplied, mixed
  into albedo, with a small alpha lift.

## Screen effects

Files: `Runtime/ScreenEffect.cs`, `Fade.cs`, `Fog.cs`, `Pixelate.cs`,
`Outline.cs`, `Screen-*.shader`, `Editor/ScreenEffectConfigDrawer.cs`.

`ScreenEffect` is a concrete component ("Screen Effect") as well as the base
class; its two virtual methods do nothing, so used directly it applies
whatever material it's given and nothing sets that material's properties.

- **Config.** `ScreenEffectConfig` is a serialized struct: `userSetShader`
  (true means "the user gave a shader", false means "a material"), `shader`
  and `material`. `ScreenEffectConfigDrawer` draws a "Shader"/"Material"
  popup and one object field, and clears the other field when you change
  one (outside Play mode).
- **Material lifecycle.** The private `Material` getter creates a
  `HideAndDontSave` material from `shader` the first time it's needed
  (`OnRenderImage`), and stores it in `m_config.material`. `OnDisable`
  destroys it, only when `userSetShader` is true. A material you supplied is
  never destroyed.
- **`Start` decides whether the component lives** (probed in Edit mode):
  it adds `m_depthTextureMode` to the camera's `depthTextureMode` (once, and
  never removes it); then, **if a material is already set it clears
  `shader`**, and **if there's neither a material nor a supported shader it
  sets `enabled = false`**. Because the components are `[ExecuteAlways]`,
  adding one with nothing assigned switches it off in the saved scene, and
  assigning a shader afterward needs the checkbox ticked again. The clearing
  of `shader` is why a component that has already made its material (in
  Edit mode, say) can't re-make it once `OnDisable` has destroyed it
  (probed by calling `Start` and `OnDisable` in turn; whether a material
  made in Edit mode survives into Play mode wasn't checked).
- **`InitializeMaterial` runs once per session** at the first render
  (`m_wasSetThisSession` isn't serialized); `UpdateMaterial` runs every
  frame. All four subclasses leave `InitializeMaterial` empty.
- **Depth.** Fog needs `Depth` and Outline needs `DepthNormals` in the
  component's *Depth Texture Mode* field, default `None`: neither sets it.
  Fog's `m_color` defaults to `(0, 0, 0, 0)`, transparent black.
- **Fog** reads the raw `_CameraDepthTexture` value, not linear depth, and
  the component multiplies its start and end sliders (0 to 10) by 0.01. The
  ramp clamps the raw value between `_End` and `_Start` and blends the
  fog color in below `_Start`, which only makes sense with **reversed-Z**
  (0 at the far plane): sky and far geometry take the fog color. On a
  platform without reversed-Z, near is 0 and the ramp runs backward.
- **Pixelate** divides the screen into `_Amount` by `_Amount` cells
  whatever the aspect ratio, so cells aren't square on a wide screen.
- **Outline** (after Ronja's tutorial, per `index.md`) compares each pixel's
  depth and normal with its four neighbors from
  `_CameraDepthNormalsTexture`; the decoded 0-to-1 depth is multiplied by
  `_ProjectionParams.z` (the far plane) before the differences are taken.
- **Fade** darkens and desaturates; its gray is `(r + g + b) * 0.333`, not a
  luminance weighting.
- **Several effects on one camera work**: `Fade` and `Fog` coexist (probed);
  a second `Fade` is refused. Each is its own `OnRenderImage` blit.

## Unused code

- `Outline.UpdateMaterial` sets `_viewToWorld`, which `Screen-Outline.shader`
  doesn't declare.
- The floats `_ToneCount`, `_BlendMode` and `_SourceChannel` (both Retone
  shaders) are never read by shader code; only the keywords are.
- The sample material `M_ScreenRetone` stores a `_PostScreen` color that no
  shader declares (an older property name).

## Known issues

Bugs found and not fixed. All were found by reading; none was seen
rendering, because a batch run has no GPU output (`## Verifying a change`).
Where a number was probed, it says so.

- **Sprite, Normal blend applies alpha twice.** `Frag` ends with
  `c.rgb *= c.a` (premultiplied output), but `SpriteBaseGUI`'s "Normal"
  case and the shader's default `_SrcBlend` use `SrcAlpha`, which multiplies
  by alpha again. The presets store `_SrcBlend` 1 (`One`), which is correct
  (probed: a new material has 5, a preset 1). A partly transparent edge
  comes out darker on a material whose mode was set in the inspector.
- **Sprite, tint alpha 0 is both "no tint" and "invisible renderer".** The
  guard `IN.color.a != 0.0` skips the tint and the alpha multiply, and
  `IN.color.a` includes `SpriteRenderer.color.a`, so fading a renderer to
  alpha 0 leaves the sprite at full opacity and untinted. Stroke's test uses
  half of `IN.color.a`, so on a new material (tint alpha 0, probed) Stroke
  draws nothing until the tint alpha is raised.
- **Retone (object), screen UVs aren't divided by `w`.** `frag` uses
  `screenUV.xy` straight from `ComputeScreenPos`, which needs `/ w` for a
  perspective camera; undivided, the tone pattern scales with distance from
  the camera (an orthographic camera has `w` = 1 and is unaffected).
  `Screen-Retone` uses plain `uv` and is fine.
- **Fog runs backward without reversed-Z** (see Screen effects).
- **`SpriteBaseGUI.RemoveAllTintBlendModes` omits seven keywords:**
  `_TINTBLENDMODE_` `PINLIGHT`, `HARDMIX`, `EXCLUSION`, `HUE`, `SATURATION`,
  `COLOR` and `LUMINOSITY`. Unity's `[KeywordEnum]` drawer also writes the
  group, which may cover for it; not checked in the Editor. If both stay on,
  the earlier one in the shader's `#if` chain wins, so a Hue material set
  from Pin Light would keep Pin Light.

## Verifying a change

1. **Compile in batch mode:**
   `Unity -batchmode -nographics -quit -projectPath <project> -logFile
   <log>`, then search the log for `error CS`. A shader error does not show
   there; use step 2.
2. **Check the shaders import cleanly.** From an `-executeMethod` probe,
   `Shader.Find(name)` then `ShaderUtil.ShaderHasError(shader)` and
   `ShaderUtil.GetShaderMessages(shader)` for all nine names above (all were
   clean on Metal in Unity 6000.3.11). This compiles for the Editor's
   graphics API only, not Direct3D, Vulkan or GLES.
3. **Keywords and properties can be probed headless.** Load a material,
   read `shaderKeywords`, `IsKeywordEnabled`, `GetFloat`; call a component's
   private `Start`, `Material` getter and `UpdateMaterial` by reflection
   (this is how the lifecycle above was checked). Sample materials live
   under `Samples~`, which Unity ignores: copy them into `Assets/` first.
   Delete the probe afterward and `git restore UnityPackages.slnx` if the
   batch run rewrote it.
4. **Needs a person in the Editor:** how anything *looks* (a batch run draws
   nothing, so none of the known issues above was seen rendering), the
   inspectors (`OnGUI` needs a `MaterialEditor`), and the three sample
   scenes. Check blend and tint changes on the Sprite sample and Foam and Fog
   on the Water sample with a camera that has depth enabled.

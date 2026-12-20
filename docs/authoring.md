# DIY Chef & Hat Authoring Guide

[中文指南](authoring_CN.md) · [Back to README](../README.md#english)

Each DIY chef or DIY hat consists of Wavefront `.obj` meshes, `.png` textures, and `.txt` material parameter files.

## Sharing limits

Each chef or hat has an 8 MiB package limit and a shared 128 MiB decode budget for geometry and unique textures. A triangle typically costs 108 bytes. Each texture counts as its packaged width × height × 4 bytes, so a 2048 × 2048 texture costs 16 MiB. Keep the part names you need. The plugin reuses identical PNG files automatically.

If a limit is exceeded, an in-game notice names the resource and the reason. Reduce polygon counts or texture dimensions for the decode budget. Simplify meshes or texture detail for the package limit. If only older clients are affected, teammates can update the plugin or install the same appearance locally. Those clients require at most 32 MiB of geometry, 64 MiB total after expanding texture references, and an 8 MiB compatibility package.

## Creating a DIY Chef

In the directory containing `DIYChefFastInit.dll`, put your chef in `Resources/<FolderName>/` and add `<FolderName>` to `prefer.txt` to make it selectable. Internally, the chef name is prefixed with `Chef_` unless `<FolderName>` already starts with `Chef_`.

### Required files

- **Head mesh**: `Head.obj`
- **Main texture & material**: `t_Head.png` and `m_Head.txt`
- **Hand meshes**: `Hand_Grip_L.obj`, `Hand_Grip_R.obj`, `Hand_Open_L.obj`, `Hand_Open_R.obj` (only applied if the template body contains matching `Hand*` children)
- Keep the plain text **INFO file**. Its legacy ID can be omitted or repeated. Older tools may still require a unique number from 0 through 254.
  - Optional: `BODY=<OfficialHeadName>` selects a different official body template (for example `BODY=Chef_Snowman`).

### Optional part meshes

All 18 supported `.obj` part names and their bone bindings:

| Part `.obj` | Bound bone(s) | Notes |
| --- | --- | --- |
| `Head`, `Head1`, `Head2` | `Head` | `Head1` / `Head2` are extra parts fixed to the head. |
| `Eyes`, `Eyes2_Blinks`, `Eyebrows` | `Eyes`, `Eyes2_Blinks`, `Eyebrows` | Open eyes, closed/blink eyes, and eyebrows. Static thumbnails automatically exclude `Eyes2_Blinks`. |
| `Hand_Grip_L`, `Hand_Grip_R`, `Hand_Open_L`, `Hand_Open_R` | `LeftHand` / `RightHand` | Open and gripping hand poses. |
| `Tail` | `Jnt_Tail` | Hidden automatically when the chef carries a backpack. |
| `Body_Body` | `Body_Top` + `Jnt_Body` | Bound by vertex height weights (spring-like bend). The original template body is removed **if and only if** `Body_Body.obj` is provided (an empty `.obj` is allowed to hide the body). |
| `Body_Top`, `Body_NeckTie`, `Body_Tail`, `Body_Bottom` | `Body_Top`, `NeckTie`, `Jnt_Tail`, `Jnt_Body` | Single-bone body parts. `Body_Tail` stays visible when carrying a backpack. All `Body_*` parts hide when entering a cannon. |
| `Wheelchair` | `Jnt_Wheelchair` | Custom vehicle mesh. |
| `Knife` | `HeldItem` | Replaces the knife in Frontend and Knife / Cleaver / Hatchet / Hammer in InGame (not applied in UI models). |

> - Empty `.obj` files are supported and can be used to hide a template part.
> - Meshes exceeding 65,535 expanded vertices automatically use 32-bit triangle indices (`IndexFormat.UInt32`).
> - Fully transparent pixels in body textures are tinted with the player's chef color (blue / red / green / yellow).

### Textures and materials

Each part can provide its own `t_<Part>.png` texture and `m_<Part>.txt` material file. Missing files fall back in order:

- Non-body parts: `t_<Part>.png` → `t_Head.png` (same for `m_`)
- `Body_*` parts: `t_<Part>.png` → `t_Body.png` → `t_Head.png` (same for `m_`)

Material files use `Key=Float` lines (invariant decimal format), applied via `Material.SetFloat`:

| Parameter | Meaning |
| --- | --- |
| `_Brightness_Intensity` | Overall lighting intensity (available for body parts) |
| `_Metallic` | Metallicity |
| `_RimIntensity` | Rim light intensity |
| `_RimPower` | Rim light falloff |
| `_Roughness` | Smoothness (higher values produce smoother surfaces) |

## Creating a DIY Hat

Place your hat in `Resources/HATS/<HatName>/` under the plugin directory. The game discovers installed hats on startup and whenever it reloads `prefer.txt`.

### Required files

- `<HatName>.obj` (bound to `HatBase`)
- `t_<HatName>.png`
- `m_<HatName>.txt`

### Reserved hat names

Do not use any of the following names for a custom hat folder: `None`, `Santa`, `Festive`, `Baseballcap`, `Baseball`, `Fancy`, or `@default`.

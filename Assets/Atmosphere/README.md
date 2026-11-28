# Water and fog (URP)

One renderer feature (`Atmosphere`, already added to `PC_Renderer` and `Mobile_Renderer`) draws everything.
Scenes without any of the components below are not affected.

Add with **GameObject > Atmosphere > ...**

| Component | What it does | Placing it |
|---|---|---|
| `WaterSurface` | Surface, view from below and above, waterline, sky above water, underwater fog, light shafts, caustics | Y position = water level |
| `HeightFog` | Fog over the whole scene that thins out with height | Y position = height with full density |
| `LocalFogVolume` | A patchy cloud of fog, box or ellipsoid | Move / rotate / scale it. Max 8 drawn at once |

All settings update live in the editor. Enable *Always Refresh* in the Scene view to see the waves move,
and use the Scene view's fog toggle to hide the effect while editing.

## Gameplay

```csharp
var water = WaterSurface.Active;
float surfaceY = water.GetHeight(fish.position);   // includes waves, matches the picture
bool inWater   = water.IsUnderwater(fish.position);
```

## Things to know

- Sprites do not write depth, so the feature redraws them into its own depth buffer.
  Pixels less opaque than *Alpha Cutoff* are fogged like whatever is behind them.
- Other transparent things (particles, glass, the floor plane) are fogged like whatever is behind them.
  For a see-through mesh that should use its own distance, add the `FogDepth` component (the floor plane has it).
- Above the water line, everything farther than **Backdrop Distance** (40 m) is replaced by sky.
  That hides the tall underwater background. Raise it if you add far scenery above the water.
- Particles show against the sky, but seen from above *against the water surface* they get painted over.
- First setup of a scene: **GameObject > Atmosphere > Set Up Water And Fog In This Scene**
  (values made for SampleScene 1), then save.
- The water is an endless plane without a mesh, so it has no collider.
- The view of the surface from below is stylized on purpose (a physically correct one is a plain mirror
  from this camera angle). See *Underside Color* and *Underside See Through*.

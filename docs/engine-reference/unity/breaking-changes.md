# Unity 6.3 LTS — Breaking Changes

**Last verified:** 2026-02-13

This document tracks breaking API changes and behavioral differences between Unity 2022 LTS
(likely in model training) and Unity 6.3 LTS (current version). Organized by risk level.

## HIGH RISK — Will Break Existing Code

### Entities/DOTS API Complete Overhaul
**Versions:** Entities 1.0+ (Unity 6.0+)

```csharp
// ❌ OLD (pre-Unity 6, GameObjectEntity pattern)
public class HealthComponent : ComponentData {
    public float Value;
}

// ✅ NEW (Unity 6+, IComponentData)
public struct HealthComponent : IComponentData {
    public float Value;
}

// ❌ OLD: ComponentSystem
public class DamageSystem : ComponentSystem { }

// ✅ NEW: ISystem (unmanaged, Burst-compatible)
public partial struct DamageSystem : ISystem {
    public void OnCreate(ref SystemState state) { }
    public void OnUpdate(ref SystemState state) { }
}
```

**Migration:** Follow Unity's ECS migration guide. Major architectural changes required.

---

### Input System — Legacy Input Deprecated
**Versions:** Unity 6.0+

```csharp
// ❌ OLD: Input class (deprecated)
if (Input.GetKeyDown(KeyCode.Space)) { }

// ✅ NEW: Input System package
using UnityEngine.InputSystem;
if (Keyboard.current.spaceKey.wasPressedThisFrame) { }
```

**Migration:** Install Input System package, replace all `Input.*` calls with new API.

---

### URP/HDRP Renderer Feature API Changes
**Versions:** Unity 6.0+

```csharp
// ❌ OLD: ScriptableRenderPass.Execute signature
public override void Execute(ScriptableRenderContext context, ref RenderingData data)

// ✅ NEW: Uses RenderGraph API
public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
```

**Migration:** Update custom render passes to use RenderGraph API.

---

## MEDIUM RISK — Behavioral Changes

### Addressables — Asset Loading Returns
**Versions:** Unity 6.2+

Asset loading failures now throw exceptions by default instead of returning null.
Add proper exception handling or use `TryLoad` variants.

```csharp
// ❌ OLD: Silent null on failure
var handle = Addressables.LoadAssetAsync<Sprite>("key");
var sprite = handle.Result; // null if failed

// ✅ NEW: Throws on failure, use try/catch or TryLoad
try {
    var handle = Addressables.LoadAssetAsync<Sprite>("key");
    var sprite = await handle.Task;
} catch (Exception e) {
    Debug.LogError($"Failed to load: {e}");
}
```

---

### Physics — Default Solver Iterations Changed
**Versions:** Unity 6.0+

Default solver iterations increased for better stability.
Check `Physics.defaultSolverIterations` if you rely on old behavior.

---

## LOW RISK — Deprecations (Still Functional)

### UGUI (Legacy UI)
**Status:** Deprecated but supported
**Replacement:** UI Toolkit

UGUI still works but UI Toolkit is recommended for new projects.

---

### Legacy Particle System
**Status:** Deprecated
**Replacement:** Visual Effect Graph (VFX Graph)

---

### Old Animation System
**Status:** Deprecated
**Replacement:** Animator Controller (Mecanim)

---

## Platform-Specific Breaking Changes

### WebGL
- **Unity 6.0+**: WebGPU is now the default (WebGL 2.0 fallback available)
- Update shaders for WebGPU compatibility

### Android
- **Unity 6.0+**: Minimum API level raised to 24 (Android 7.0)

### iOS
- **Unity 6.0+**: Minimum deployment target raised to iOS 13

---

## Migration Checklist

When upgrading from 2022 LTS to Unity 6.3 LTS:

- [ ] Audit all DOTS/ECS code (complete rewrite likely needed)
- [ ] Replace `Input` class with Input System package
- [ ] Update custom render passes to RenderGraph API
- [ ] Add exception handling to Addressables calls
- [ ] Test physics behavior (solver iterations changed)
- [ ] Consider migrating UGUI to UI Toolkit for new UI
- [ ] Update WebGL shaders for WebGPU
- [ ] Verify minimum platform versions (Android/iOS)

---

**Sources:**
- https://docs.unity3d.com/6000.0/Documentation/Manual/upgrade-guides.html
- https://docs.unity3d.com/Packages/com.unity.entities@1.3/manual/upgrade-guide.html

---

> **Appended 2026-11-01 by `/setup-engine`** for the project pin Unity 6000.5.10f1 (6.5).
> Sources fetched 2026-11-01: [W64] https://docs.unity.com/en-us/engine/6000.6/manual/whats-new/unity64 · [W65] https://docs.unity.com/en-us/engine/6000.5/manual/whats-new/unity65 · [U64] https://docs.unity3d.com/6000.4/Documentation/Manual/UpgradeGuideUnity64.html · [U65] https://docs.unity.com/en-us/engine/6000.5/manual/upgrade-guides/upgrade-guide-unity65.
> Fetched through a summarising tool, so wording is not guaranteed verbatim. Risk tags are
> judgements for a 2D URP project. Patch-level changes (6000.4.x / 6000.5.x release notes)
> were not fetched and are NOT SOURCEABLE here.

## 6.3 → 6.4

- **HIGH** — `EntityId` replaces `InstanceID`; InstanceID methods are deprecated (warnings). An `EntityId` cannot be represented by a single int: int casts, sign checks, `Object.GetHashCode` as an id, `ToString()` + `int.Parse`, and sorting by id for creation order may break. [W64]
- **MEDIUM** — URP Compatibility Mode is removed for custom render passes, and the `URP_COMPATIBILITY_MODE` define is gone. Write custom passes with Render Graph. [U64] [W64]
- **MEDIUM** — `Object.Destroy` now calls `OnDisable` on components of all descendant GameObjects (before: the GameObject and its direct children only). Remove manual workarounds that propagate `OnDisable`, or they run twice. [U64]
- **MEDIUM** — Artifact dependencies reimport only when the dependency's output changes, so some `ScriptedImporter` / `AssetPostprocessor` code may stop running. Declare dependencies with `AssetImportContext.DependsOnSourceAsset` / `DependsOnArtifact`. [U64]
- **LOW** — SRP Core's dependency on `com.unity.modules.physics` is now soft; disabling that module breaks local volumes. `IVolume` removed (use `VolumeGizmoDrawer`). [U64]
- **LOW** — `LightShadowCasterMode` renamed: `NonLightmappedOnly` → `ShadowMask`, `Everything` → `DistanceShadowMask` (auto-updated). [U64]
- **LOW** — `[SerializeReference]` classes and their ancestors are validated for `[Serializable]`; a missing attribute gives an Editor warning. [W64]
- **LOW** — Build Profiles hide the classic platform list by default in new projects. Animator "Evaluate Entry Transitions On Start" is true for new controllers, false for existing ones. [W64]
- NOT SOURCEABLE — Input System, Audio, Physics 2D, Test Framework and 2D-specific breaking changes: not stated at [U64] or [W64].

## 6.4 → 6.5

- **HIGH** — `EntityId` is now 64-bit. The obsolete int APIs (`Object.GetInstanceID`, `Resources.InstanceIDToObject`, `Selection.instanceIDs`) are compile errors: `go.GetInstanceID()` → `go.GetEntityId()`. Storing an id in an `int` discards data (runtime error "Unexpected EntityId(...) version value... Did you accidentally downcast"). Do not key dictionaries on `EntityId.GetHashCode()`. Ids serialised with `ToString()` in 6.2–6.4 were 32-bit; 6.5 values are 64-bit `ulong`. [U65] [W65]
- **HIGH** — Removed obsolete shortcut members on GameObject/Component: `.rigidbody`, `.rigidbody2D`, `.camera`, `.light`, `.animation`, `.constantForce`, `.renderer`, `.audio`, `.collider`, `.collider2d`, `.hingeJoint`, `.particleSystem`, `.networkView`, `AddComponent(string)`, `SampleAnimation`, `PlayAnimation`, `StopAnimation`. Use `GetComponent<T>()` / `AddComponent<T>()`. [U65]
- **MEDIUM** — `LowLevelPhysics2D` renamed `PhysicsCore2D`; namespace `UnityEngine.LowLevelPhysics2D` → `Unity.U2D.Physics`; settings asset `PhysicsLowLevelSettings2D` → Physics Core Settings 2D. 6.3/6.4 projects auto-migrate; use `#if UNITY_6000_5_OR_NEWER` for dual-version code. Affects only code using the low-level API, not classic `Rigidbody2D`/`Collider2D`. [U65]
- **MEDIUM** — Render Pipeline Core no longer depends on `com.unity.ugui`; add it in Package Manager if uGUI came in indirectly. [U65]
- **MEDIUM** — The legacy Render Graph API is obsolete (custom SRPs must use the native render pass version); URP/HDRP on the new Render Graph are unaffected. [U65]
- **MEDIUM** — The Editor log is project-local by default (`<Project>/Logs/Editor.log`). Scripts should read `Application.consoleLogPath`; CI should pass `-logFile`; `-useGlobalLog` restores the old location. [U65] [W65]
- **MEDIUM** — Particle System Shape and Terrain Paint Detail textures now need Read/Write enabled, or the build fails. [W65]
- **MEDIUM** — Unity ships System.Text.Json, System.Collections.Immutable, System.Reflection.Metadata and System.Runtime.CompilerServices.Unsafe; user-supplied copies are dropped even at a different version. [U65]
- **LOW** — Rendering Debugger moved to UI Toolkit (uGUI custom-control classes removed). Some obsolete `ModelImporter` APIs are now compile errors. VR module removed. Shader Graph Reflection Probe Node deprecated. [U65]
- **LOW** — Unity Accelerator import-result caching is off by default for new projects. [W65]
- NOT SOURCEABLE — Input System, Audio, Test Framework and URP 2D Renderer breaking changes: not stated at [U65] or [W65].

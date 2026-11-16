---
name: unity-development
description: Unity development skill for writing, debugging, and testing C# scripts using professional best practices
---

# Unity Development Skill

## Unity Version & Environment
- Unity 2023.2.20f1
- C# 9.0 (Roslyn compiler) — records NOT supported in serialized types, init-only setters need `IsExternalInit` workaround
- .NET Standard 2.0 API compatibility
- Mono scripting backend (not IL2CPP)
- Built-in Render Pipeline
- Standard Input Manager (old input system)
- TextMesh Pro for UI
- Target: StandaloneWindows64

## C# Coding Standards (adopted from Unity official C# style guide)

### Naming
- **Classes, Methods, Properties, Public Fields**: PascalCase
- **Private fields**: `_camelCase` with underscore prefix
- **Serialized fields**: `[SerializeField] private Type _camelCase;` and PascalCase naming in Inspector
- **Parameters, local variables**: `camelCase` (no prefix)
- **Constants**: `PascalCase` (not SCREAMING_SNAKE_CASE unless legacy)
- **Interfaces**: `I` prefix + PascalCase
- **Enums**: PascalCase type, PascalCase values
- **Namespace**: `Company.Project.Module` or folder-based

### Layout & Formatting
- Allman braces (braces on new line)
- 4 spaces per indent (no tabs)
- `#region` for logical grouping only in large files
- `using` directives inside namespace
- One class per file (exceptions: small helper types)
- 80-120 character line limit

### Class Design
- Prefer `[SerializeField] private` over `public` for Inspector exposure
- Use `[Header("")]` and `[Tooltip("")]` attributes
- Use `SerializeField` for runtime debug values
- Avoid `FindObjectOfType` in Update/FixedUpdate — cache in Start/Awake
- Use `GetComponent` sparingly — prefer direct references set in Inspector

## MonoBehaviour Lifecycle Best Practices

```csharp
// Correct initialization order
private void Awake() {
    // 1. Component references (GetComponent)
    // 2. Null checks
    // 3. Initialize state (not dependent on other objects)
}

private void Start() {
    // 1. External references (FindObjectOfType, Find)
    // 2. Subscribe to events
    // 3. Initial state setup
}

private void OnDestroy() {
    // Unsubscribe from events
    // Cleanup resources
}
```

- Never use `Find`, `FindObjectOfType`, or `FindGameObjectsWithTag` in Update/LateUpdate/FixedUpdate
- Cache component references in Awake/Start
- Use `CompareTag` instead of `gameObject.tag == "string"`
- Prefer `TryGetComponent` over `GetComponent` + null check

## Memory & Performance
- Cache `GetComponent` results
- Use `string.Empty` not `""` (minor, but consistent)
- Avoid LINQ in performance-critical paths (allocates GC)
- Use `for` over `foreach` in hot paths (Unity 2023.2 still allocates foreach on some collections)
- Object pooling for frequently instantiated/destroyed objects
- Use `Time.deltaTime` consistently, never `Time.fixedDeltaTime` in Update
- Use `Mathf` over `Math` for float operations

## Debugging Strategy
1. Check Unity Console for compile errors first (use `unity_get_compilation_errors`)
2. Check runtime errors via `unity_console_log`
3. Use `Debug.Log` with context: `Debug.Log("message", gameObject)`
4. For serialization issues: check `[SerializeField]`, `[System.Serializable]`
5. For performance: use `unity_profiler_get_cpu_timeline` / `unity_profiler_get_memory`
6. Play Mode: `unity_play_mode` to control
7. Scene capture: `unity_graphics_scene_capture` / `unity_graphics_game_capture` for visual inspection

## Testing
- Use `[ExecuteAlways]` for Editor-time testing only when necessary
- Use `Debug.Break()` or `Debug.LogError()` to halt and inspect
- Use `unity_profiler_get_cpu_timeline` to identify performance hotspots
- Check component properties via `unity_component_get_properties`
- Verify GameObject state via `unity_gameobject_info`
- Use `unity_search_missing_references` to find broken references

## Common Pitfalls (Unity 2023.2)
- No `async`/`await` in serialized types
- No records in `[Serializable]` classes
- No init-only setters without workaround
- `MonoBehaviour` fields lose values on domain reload if not serialized
- `[ExecuteAlways]` scripts run both in Editor and Play Mode — guard with `Application.isPlaying`
- `OnValidate()` called on every Inspector change — keep it cheap
- `Resources.Load` paths are case-sensitive on some platforms

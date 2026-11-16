# Unity MCP Instructions

This project uses **AnkleBreaker Unity MCP Server** for AI-assisted Unity development.

## MCP Server Setup
- Server path: `unity-mcp-server/src/index.js`
- Unity plugin: `https://github.com/AnkleBreaker-Studio/unity-mcp-plugin.git`
- Unity plugin is installed via UPM in Unity Editor
- Before using MCP tools, ensure Unity Editor is open with the plugin loaded
- Always include `port: 7890` in all unity_* tool calls for parallel safety

## Project Info
- **Unity**: 2023.2.20f1, C# 9.0, .NET Standard 2.0, Mono backend
- **Render Pipeline**: Built-in
- **Input**: Standard Input Manager (`Input.GetKey`/`Input.GetKeyDown`)
- **UI**: TextMesh Pro, Canvas-based
- **Platform**: StandaloneWindows64
- **Project Type**: Pressure measurement simulation (НИР Маршалов)
- **Existing scenes**: `SampleScene.unity`, `3D Scene.unity`

## Development Rules

### Code Style & Conventions
- **Naming**: Classes PascalCase, methods/properties PascalCase, private fields `_camelCase` with underscore prefix, public fields PascalCase
- **Serialized fields**: `[SerializeField] private Type _fieldName;` — never `public` for Inspector exposure
- **Namespaces**: folder-based (`IKCSU260.*`, `Pressure`, `Controllers`, `_3D` — but actually use `ThreeD` since C# doesn't allow digit prefix). Root scripts stay in global namespace.
- **Braces**: Allman style (new line), 4 spaces indent
- **Comments**: In Russian (consistent with existing codebase)
- **Regions**: Use `#region` for logical grouping in files >100 lines
- **`using` directives**: inside namespace

### Unity Lifecycle
- `Awake()` — self references (`GetComponent`), local state
- `Start()` — external references, event subscriptions, initialization
- `Update()` — per-frame logic (cameras, input, animations)
- `OnDestroy()` — cleanup, unsubscribe from events
- No `FindObjectOfType` in Update/FixedUpdate — cache in Start
- Prefer `TryGetComponent` over `GetComponent` + null check
- Use `CompareTag` over `gameObject.tag ==`

### Architecture Patterns (from codebase analysis)
- **Interface interaction**: `IInteractable` with `Interact()`/`StopInteraction()`/`OnHoverEnter()`/`OnHoverExit()`
- **Bridge pattern**: `PressureDataBridge` mediates between pressure controller and IKSU module
- **Manual initialization**: `Initialize()` method for explicit dependency ordering (instead of relying on Awake/Start order)
- **Events**: `System.Action` for cross-module communication (not UnityEvents)
- **No Singleton pattern** in this project — prefer dependency injection via Inspector references

### Performance Rules
- Cache all `GetComponent` and `FindObjectOfType` results
- Avoid LINQ in Update/FixedUpdate
- Use `for` loops over `foreach` in performance-critical paths
- Use object pooling for frequently spawned objects
- Always multiply by `Time.deltaTime` for frame-rate independent movement
- Use `Mathf` not `System.Math` for float operations

### Debugging Protocol
1. Always check compilation errors first: `unity_get_compilation_errors`
2. Check runtime errors: `unity_console_log`
3. For visual issues: `unity_graphics_scene_capture` or `unity_graphics_game_capture`
4. For physics: check Rigidbody/collider properties via `unity_component_get_properties`
5. For broken references: `unity_search_missing_references`
6. Use Play Mode control: `unity_play_mode`
7. For performance profiling: `unity_list_advanced_tools` then profiler tools

### C# 9.0 Limitations (Unity 2023.2)
- Records NOT supported in `[Serializable]` types
- Init-only setters require `IsExternalInit` workaround
- Covariant return types not supported
- Module initializers not supported
- No `async`/`await` in serialized types

### File Organization
- One class per file
- File name matches class name
- Scripts organized by module folder (`Controllers/`, `IKCSU260/`, `Pressure/`, `3D/`, etc.)
- Prefabs in `Resources/` or dedicated folders

## MCP Tool Usage Tips
- Use `unity_list_advanced_tools` to discover all available advanced tools (254 advanced tools available)
- Use `unity_get_project_context` to get project-specific documentation
- Always capture scene/game view for visual debugging: `unity_graphics_scene_capture`
- For prefab operations: use prefab tools from `unity_list_advanced_tools`
- For UI work: use Canvas and UI element tools
- For animation: use animation tools
- To find GameObjects: `unity_search_by_name`, `unity_search_by_component`, `unity_search_by_tag`, `unity_search_by_layer`

# GitHub MCP Instructions

This project uses **gh-mcp** (shuymn/gh-mcp) for AI-assisted GitHub operations.

## MCP Server Setup
- Server: `gh mcp` (GitHub CLI extension)
- Authenticated as: Olwynion
- Uses bundled `github-mcp-server` internally

## Available Capabilities
- Repository management (create, view, search)
- Issues (create, edit, comment, list)
- Pull Requests (create, review, merge, list)
- File operations (read, write, create commits)
- Search (code, issues, PRs, repos)
- Branch management
- Release management

## Tips
- Uses existing `gh` authentication (no PAT needed)

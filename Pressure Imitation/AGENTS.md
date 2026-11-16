# Unity MCP Instructions

This project uses **AnkleBreaker Unity MCP Server** for AI-assisted Unity development.

## MCP Server Setup
- Server path: `unity-mcp-server/src/index.js`
- Unity plugin: `https://github.com/AnkleBreaker-Studio/unity-mcp-plugin.git`
- Unity plugin is installed via UPM in Unity Editor
- Before using MCP tools, ensure Unity Editor is open with the plugin loaded

## Available Capabilities
- Scene management (create/open/save scenes)
- GameObject manipulation (create, delete, transform)
- Component management (add, remove, modify properties)
- Asset management (import, create, search)
- C# script creation and editing
- Build pipeline (Windows, macOS, Linux, Android, iOS, WebGL)
- Play Mode control (play, pause, stop)
- Profiling and debugging
- Physics (raycasts, overlaps)
- Terrain, NavMesh, Animation
- Shader Graph and Amplify Shader Editor (if installed)
- UI creation (Canvas, UI elements)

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
- Use `unity_list_advanced_tools` to discover all available advanced tools
- MCP bridge runs on port 7890 by default
- The Unity plugin must be installed for Editor tools to work

# Development Rules
- **Never** revert/rollback code without explicit user permission
- **Never** push/commit without explicit user permission
- When restoring old code, try git first. If not in git, ask the user — do NOT guess from memory

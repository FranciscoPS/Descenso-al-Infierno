# Technical Preferences

<!-- project.yaml at the repo root is the machine-readable source of truth for
     engine, specialists, naming, performance, platform, and testing.framework.
     This file is the human-readable LEGACY FALLBACK: agents and skills resolve
     each key from project.yaml first and fall back here only when the
     project.yaml key is absent. /setup-engine dual-writes both.
     Forbidden patterns and allowed libraries are NOT migrated — they live only
     in this file. Populated by /setup-engine; updated as decisions are made. -->

## Engine & Language

- **Engine**: Unity 6000.3.5f2 (Unity 6.3 LTS)
- **Language**: C#
- **Rendering**: Built-in Render Pipeline (Shader Graph, Built-In target; no URP/HDRP installed)
- **Physics**: PhysX (global `SimulationMode.Script`; the dice simulate their own local physics scene)

## Input & Platform

<!-- Written by /setup-engine. Read by /ux-design, /ux-review, /test-setup, /team-ui, and /dev-story -->
<!-- to scope interaction specs, test helpers, and implementation to the correct input methods. -->

- **Target Platforms**: PC (Windows and macOS standalone builds)
- **Input Methods**: Keyboard/Mouse
- **Primary Input**: Keyboard/Mouse (mouse-driven: left click, drag, right click / Escape to cancel)
- **Gamepad Support**: None
- **Touch Support**: None
- **Platform Notes**: Classic Input Manager (`activeInputHandler: 0`), uGUI with `StandaloneInputModule`. Framing and UI are designed for a 16:9 view (reference 1600 x 900).

## Naming Conventions

- **Classes**: PascalCase (e.g., `CombatSession`)
- **Variables**: camelCase; private fields are mixed in the existing code (`controller` and `_boundController` both appear)
- **Signals/Events**: past tense, PascalCase, no `On` prefix (e.g., `PhaseChanged`, `PlacementCommitted`)
- **Files**: PascalCase matching the class (e.g., `CombatSession.cs`)
- **Scenes/Prefabs**: PascalCase (e.g., `MesaAuto.unity`, `Carta.prefab`)
- **Constants**: PascalCase (e.g., `ActiveFps`)

## Performance Budgets

- **Target Framerate**: [TO BE CONFIGURED]
- **Frame Budget**: [TO BE CONFIGURED]
- **Draw Calls**: [TO BE CONFIGURED]
- **Memory Ceiling**: [TO BE CONFIGURED]

## Testing

- **Framework**: [TO BE CONFIGURED]
- **Minimum Coverage**: [TO BE CONFIGURED]
- **Required Tests**: Balance formulas, gameplay systems, networking (if applicable)

## Forbidden Patterns

<!-- Add patterns that should never appear in this project's codebase -->
- [None configured yet — add as architectural decisions are made]

## Allowed Libraries / Addons

<!-- Add approved third-party dependencies here -->
- [None configured yet — add as dependencies are approved]

## Architecture Decisions Log

<!-- Quick reference linking to full ADRs in docs/architecture/ -->
- [No ADRs yet — use /architecture-decision to create one]

## Engine Specialists

<!-- Written by /setup-engine when engine is configured. -->
<!-- Read by /code-review, /architecture-decision, /architecture-review, and team skills -->
<!-- to know which specialist to spawn for engine-specific validation. -->

- **Primary**: unity-specialist
- **Language/Code Specialist**: unity-specialist (C# review — primary covers it)
- **Shader Specialist**: unity-shader-specialist (Shader Graph, HLSL; this project is Built-in Render Pipeline, not URP/HDRP)
- **UI Specialist**: unity-ui-specialist (this project's UI is uGUI Canvas, not UI Toolkit)
- **Additional Specialists**: unity-dots-specialist (ECS, Jobs system, Burst compiler), unity-addressables-specialist (asset loading, memory management, content catalogs)
- **Routing Notes**: Invoke primary for architecture and general C# code review. Invoke shader specialist for rendering and visual effects. Invoke UI specialist for all interface implementation. This project uses neither DOTS nor Addressables today: the two additional specialists apply only if that changes.

### File Extension Routing

<!-- Skills use this table to select the right specialist per file type. -->
<!-- If a row says [TO BE CONFIGURED], fall back to Primary for that file type. -->

| File Extension / Type | Specialist to Spawn |
|-----------------------|---------------------|
| Game code (.cs files) | unity-specialist |
| Shader / material files (.shader, .shadergraph, .mat) | unity-shader-specialist |
| UI / screen files (Canvas prefabs, uGUI views) | unity-ui-specialist |
| Scene / prefab / level files (.unity, .prefab) | unity-specialist |
| Native extension / plugin files (.dll, native plugins) | unity-specialist |
| General architecture review | unity-specialist |

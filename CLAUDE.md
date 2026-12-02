# Descenso al Infierno -- Game Studio Agent Architecture

Turn-based tactical card combat on a 3D table (thesis project, SAE Institute),
developed with the Claude Code Game Studios framework: 49 coordinated Claude
Code subagents. Each agent owns a specific domain, enforcing separation of
concerns and quality.

## Technology Stack

- **Engine**: Unity 6000.3.5f2 (Unity 6.3 LTS)
- **Language**: C#
- **Version Control**: Git with trunk-based development
- **Build System**: Unity Build Pipeline (Build Profiles, built from the editor)
- **Asset Pipeline**: Unity Asset Import Pipeline (`Resources/`; no Addressables)

> **Note**: Use the Unity agent set (`unity-specialist`, `unity-shader-specialist`,
> `unity-ui-specialist`). The Godot and Unreal sets do not apply to this project.

## Este proyecto

El juego ya existía antes de adoptar el framework. Lo que sigue manda sobre los
valores por defecto que el framework asume para Unity.

- **Fuente de verdad técnica**: `README.md` documenta el código, los assets, las
  reglas implementadas y las decisiones de arquitectura. Pesa ~80 KB: leer la
  sección que haga falta, no el archivo entero.
- **Código**: la raíz de código es `Assets/`. Juego en
  `Assets/DescensoCartas3D/Scripts/` (reglas de combate en `Scripts/Combat/`,
  sus vistas en `Scripts/Combat/Vistas/`), herramientas de editor en
  `Assets/DescensoCartas3D/Editor/`, menús y selección de personajes en
  `Assets/UI/Scripts/`. Espacio de nombres `DescensoCartas3D.*`.
- **Escena de trabajo y de build**: `Assets/DescensoCartas3D/Scenes/MesaAuto.unity`.
- **Lo que este proyecto NO usa** (y no se migra sin una decisión explícita):
  URP/HDRP (es Built-in Render Pipeline, con Shader Graph en target Built-In),
  UI Toolkit (es uGUI), el Input System nuevo (es Input Manager clásico),
  Addressables y DOTS.
- **Pruebas**: tests EditMode (NUnit) en `Assets/Tests/EditMode/Editor/`. La
  subcarpeta `Editor` es obligatoria: el juego no usa `.asmdef`, así que solo el
  ensamblado predefinido `Assembly-CSharp-Editor` puede referenciar el código del
  juego; `Scripts/AssemblyInfo.cs` le abre los `internal`. `com.unity.test-framework`
  es dependencia explícita del manifiesto. Se corren con `commands.test` (Unity
  cerrado) o desde Window > General > Test Runner. Las validaciones de editor
  (`CombatRulesValidation`, `DiceValidation`, `PerformanceValidation`...) siguen
  siendo menús, no tests. `Assets/Tests/PlayMode/` no existe todavía.
- **`Docs/` es `docs/`**: las rutas `docs/...` del framework (ADRs, referencia
  del motor, registros) viven dentro de la carpeta `Docs/` que ya existía, junto
  a `Docs/Devlog`, `Docs/VFX`, `Docs/Performance` y `Docs/Builds`. macOS y
  Windows no distinguen mayúsculas, así que ambas rutas abren lo mismo. No crear
  una segunda carpeta `docs/` ni renombrar la existente.
- **Unity en modo batch**: `commands.test` y `commands.smoke` abren el proyecto
  con `-batchmode`, y Unity no abre un mismo proyecto en dos instancias. Con el
  editor abierto fallan: avisar y pedir que se cierre antes de lanzarlos.
- **Siempre directo en este proyecto** (Francisco, 2026-12-02):
  - Nada de proyectos espejo ni de copias del proyecto para trabajar o probar.
  - Los cambios (código, prefabs, escenas, materiales) se hacen en los archivos de
    este proyecto. Nunca se le pide a Francisco que corra un menú o una herramienta.
  - En lo posible, sin herramientas intermedias.
  - Lo que exige correr Unity (tests, capturas, regenerar mallas) se junta en una
    tanda, con el editor cerrado.
- **Idioma**: la documentación del juego y la conversación con el equipo son en
  español.
- **Diseño y backlog fuera del repo**: el GDD vive en Confluence y los tickets
  en Jira (proyecto `DAI`); los enlaces están en `Docs/referencias-externas.md`
  y el servidor MCP `atlassian` (`.mcp.json`) los hace legibles desde la sesión.
  Cada historia en `production/epics/` lleva la clave de su ticket (`DAI-NNN`).
- **Evidencia visual: en Jira, nunca en git.** `production/qa/evidence/` solo guarda
  texto (`stamp.txt` y el `<historia>-evidence.md`); `.gitignore` excluye sus imágenes.
  Las capturas se toman con `Editor/EvidenceCapture.cs`, se quedan en disco hasta que
  `/story-done` cierra la historia, y al cerrar se suben **como máximo 2 "antes" y 2
  "después"** a un comentario del ticket (`uploadAttachmentToJiraIssue` fase 1 +
  `addOrEditJiraIssueComment` en HTML con `inlineFileId`); después se sacan del repo
  todas las imágenes y el ticket pasa a *Listo* (`transitionJiraIssue`). Al marcar una
  historia In Progress, el ticket pasa a *En curso*. Procedimiento completo en
  `Docs/guia-de-trabajo.md`, sección "Evidencia visual y Jira".

## Project Structure

@.claude/docs/directory-structure.md

## Engine Version Reference

<!-- ENGINE-REFERENCE-IMPORT: the line under this comment is engine-specific,
     and there is none until an engine is set. /setup-engine, the grow's record
     step and /project-settings (engine.name) write
     @docs/engine-reference/<engine>/VERSION.md here for the chosen engine. Skills
     that need the pinned version read that file on demand either way. -->
@docs/engine-reference/unity/VERSION.md

## Technical Preferences

`project.yaml` at the repo root is the primary config store — engine, specialists,
naming, platform, performance, modes. Skills resolve it via `resolve_config`
(see `.claude/docs/config-resolution.md`).

`.claude/docs/technical-preferences.md` is the **legacy fallback**, read on demand
when a key is absent from `project.yaml`. It is not imported here: `project.yaml`
holds the real values.

## Coordination Rules

@.claude/docs/coordination-rules.md

## Collaboration Protocol

**User-driven collaboration, not autonomous execution.**
Every task follows: **Question -> Options -> Decision -> Draft -> Approval**

- Agents MUST ask "May I write this to [filepath]?" before using Write/Edit tools
  (exempt: `active.md` appends, agent memory, a subagent's new file at the path
  its orchestrating skill named; see `.claude/rules/agent-memory.md`)
- Agents MUST show drafts or summaries before requesting approval
- Multi-file changes require explicit approval for the full changeset
- No commits without user instruction
- A skipped or dismissed question is not an answer: act on nothing, re-ask in
  plain text and wait
- Started outside this file's folder? Warn first: hooks, deny rules and the
  ask-first mode load only when Claude Code starts here

See `docs/COLLABORATIVE-DESIGN-PRINCIPLE.md` for full protocol and examples.

> **First session with the framework?** Run `/start` and choose *Existing work*:
> it reads the project, proposes a stage, rigor and goal, and names the next step
> (`/project-stage-detect`, then `/adopt`).

## Coding Standards

@.claude/docs/coding-standards.md

## Context Management

Read `.claude/docs/context-management.md` on demand — it is a reference, not
session context. Two of its conventions are load-bearing and cited by name
elsewhere in the repo, so they are restated here rather than lost:

- **`production/session-state/active.md` is the session checkpoint.** The file is
  the memory, not the conversation. Read it first after any compaction, crash, or
  `/clear`.
- **Helpers in `.claude/scripts/` emit observations, never verdicts.** A script
  that scores or judges will eventually contradict a mode or override it cannot
  see. (Cited by `artifact-check.sh` and `adr-dep-graph.sh`.)

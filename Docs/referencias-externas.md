# Referencias externas

Documentación y seguimiento del proyecto que viven fuera del repositorio.

| Qué | Dónde | Notas |
|---|---|---|
| GDD y documentación de diseño | https://blackdoorstudios.atlassian.net/wiki/spaces/DAI/overview | Confluence, espacio `DAI` |
| Backlog y tickets | https://blackdoorstudios.atlassian.net/jira/software/projects/DAI/boards/68/backlog | Jira, proyecto `DAI`, tablero 68 |

## Cómo se usan desde Claude Code

- `.mcp.json` (raíz del repo) declara el servidor MCP `atlassian`
  (`https://mcp.atlassian.com/v2/mcp`). En cada máquina hay que aprobarlo una
  vez y autenticarse con `/mcp` (OAuth en el navegador). Con eso la sesión puede
  buscar tickets por JQL, leer y comentar issues, y leer páginas de Confluence.
- Las historias del framework en `production/epics/` se generan a partir de los
  tickets de Jira: cada `story-NNN-*.md` lleva la clave de su ticket (`DAI-NNN`)
  en el título, y los commits la citan en el cuerpo.
- La fuente de verdad del diseño es Confluence; `design/game-brief.md` es el
  resumen de una página que el framework exige a `rigor: minimal`, y debe
  enlazar a la página de Confluence de la que se derivó.
- La evidencia visual de cada historia (2 capturas "antes" y 2 "después", máximo)
  vive en un comentario de su ticket de Jira, nunca en el repositorio; el ticket pasa
  a *En curso* al empezar la historia y a *Listo* al cerrarla. Procedimiento en
  `Docs/guia-de-trabajo.md`, sección "Evidencia visual y Jira".

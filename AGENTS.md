# Project rules

- Перед созданием или изменением префаба, восстановлением связи с ним и применением переопределений проверяй всю вложенную иерархию и добавленные компоненты. Если обнаружишь посторонние или спорные объекты либо компоненты, заранее предупреди пользователя, перечисли их и укажи, где они находятся. Без явного согласования не включай их в префаб, не оставляй внутри его экземпляров при упаковке и не переноси или удаляй их самостоятельно. После сохранения проверь состав префаба и затронутых экземпляров.

- Игра называется **Confabula**. Использовать это название в общении и материалах об игре. Memories — имя папки проекта (`E:\Memories`).

- Перед перепеканием или оптимизацией островов в Blender прочитай [Docs/IslandBaking.md](Docs/IslandBaking.md). Для игровых и декоративных островов применяй разные процедуры. В меш включай только основание и скалы, деревья оставляй отдельными. Проверяй отрисовку в Unity после замены.

- Do not implement migrations, including migration of saves, quest variables, inventory IDs, or legacy gameplay state. Do not add compatibility conversions when changing data formats. Resetting incompatible saves requires explicit user authorization; never silently migrate or erase progress.

- Перед каждой сборкой обязательно сбрасывать сохранения игры. Пользователь явно разрешил этот сброс перед сборками; повторное подтверждение не требуется. Это разрешение не распространяется на миграции сохранений.

- Before building or troubleshooting WebGL, read [Docs/WebGLBuild.md](Docs/WebGLBuild.md). It records the demo-only build preparation, restoration requirements, known compatibility issues, and verification limits. Recheck current asset paths and scene dependencies before applying the recipe.

- Do only the requested work. Preserve existing user changes; inspect diffs before editing.
- Do not change unrelated scenes, prefabs, serialized references, visuals, or styling.
- List every changed file in the final response.
- Never launch Unity yourself, including through Unity Hub, command-line tools, or batch mode. When Unity is needed, ask the user to launch it and wait for them to do so.
- Never use `var` in C# code. Always write explicit types, including `foreach`, `out`, and `using` declarations. This applies to all project code, including Editor scripts and temporary tools.

## Explicit gameplay reactions — mandatory

- Interactables only launch reaction graphs. Do not introduce location-specific `Interactable` subclasses or put unique puzzle logic in an interactable. Such behavior belongs to a location-specific `CustomReaction`; use the generic `ReactionInteractable` for interaction.

The user explicitly requires that gameplay state changes be initiated explicitly through reaction graphs and custom reactions.

- Prefer existing built-in graph actions for standard behavior. Reduce custom reactions; do not add wrappers for object activity, interactivity, inventory or lighting.
- Custom reactions must not reference or invoke other custom reactions. Connect actions explicitly in the graph.
- Do not introduce `Sequence` classes or separate location-specific scenario controllers. Location-specific gameplay logic must live in `CustomReaction` subclasses, invoked explicitly through reactions. Renaming a controller without moving its entry points and behavior into custom reactions does not satisfy this requirement.
- Do not replace custom reactions with a bulk graph migration or expand the graph runtime to relocate their logic unless the user explicitly requests that architectural change.

- Never poll quest variables, inventory, collected memories, or another component's completion flags in `Update`, `LateUpdate`, `FixedUpdate`, DI ticks, repeating coroutines, or timers to discover and trigger gameplay changes.
- Do not replace polling with subscriptions to progress changes. Graph nodes must explicitly invoke the required action or `CustomReaction.Execute` where the change originates.
- Refresh dependent presentation (readiness, highlights, doors, windows, equipment) explicitly from the relevant graph actions. Do not hide polling in getters called every frame.
- Existing built-in graph actions for inventory, object activity, variables, and hints remain explicit actions; use custom reactions for component-specific behavior.
- Graph conditions must check custom variables, never inventory contents. Set acquisition flags explicitly in pickup graphs and keep them after items are consumed. Represent a grouped handoff by one result/stage variable, not a consumed flag for each item; use that result to prevent repeat handoffs.
- One location = one CustomVariableBank asset. Keep all custom variables for that location in its single bank (for example, ParkQuests). Never create separate banks for individual quests, episodes, characters, or areas within the same location. This rule does not authorize an unsolicited migration of existing banks; merge them only when requested, preserving graph/code references and saved progress.
- Store assets by their actual type: ReactionGraph in Assets/_Project/Configs/Reactions/<Location>/, StoryTextGraph in Assets/_Project/Configs/StoryTexts/<Location>/, MemoryGraph in Assets/_Project/Configs/Memories/<Location>/, and CustomVariableBank in Assets/_Project/Configs/CustomVariables/<Location>Quests.asset. Hint reaction graphs belong in the location's Reactions/Hints subfolder; their text graphs remain in StoryTexts. Never put variable banks among reaction graphs. Preserve GUIDs and .meta files when moving assets, and verify references and any literal asset paths.
- Restore already-completed progress once when binding a loaded location. Keep restoration separate from live gameplay transitions.
- Frame-based movement, rendering, input, animation interpolation, and spatial detection are not quest-state observers. They must not contain hidden progress-dependent consequences. Its continuation must be an explicit graph action, not a call from one custom reaction into another.
- UI bindings and persistence may observe changes only to display or save them, never to advance gameplay. Do not claim that all `Update` methods or all event subscriptions have been removed when only gameplay observers were audited.
- When adding a graph condition or progression change, inspect all affected paths, including item acquisition order, save restoration, and tester checkpoints.

- Never add restoration/initialization reaction graphs or an inspector field for them. Persist active hints through object state; do not replay reaction graphs when loading a save.

- Always store hint/reminder reaction graphs in Assets/_Project/Configs/Reactions/<Location>/Hints/, alongside their .meta files. Preserve asset GUIDs when moving them.

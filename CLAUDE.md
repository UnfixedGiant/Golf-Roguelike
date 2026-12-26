# Golf Roguelike

Unity 2D golf roguelike. PLAN.md holds unfinished work, PLAN-HISTORY.md finished phases, ART-PLAN.md the art rules and state.

## Delegating work (main session only)

The user has asked for work to be split between agents by complexity. This is a standing request: use these agents without being asked each time.

| Complexity | Agent | Model |
|---|---|---|
| Simple: one obvious answer, lookups, small mechanical edits | `quick` | Haiku |
| Normal: clear spec, follows an existing pattern | `builder` | Sonnet |
| Hard: unknown cause, several systems, generation, saves, performance | `expert` | Opus |

- Judge by how much thinking a task needs, not by how many lines it changes. If unsure between two levels, pick the higher one.
- If the main session can finish it in a few tool calls, do it directly. Starting an agent costs more than that.
- Split a large request into independent parts and start those agents together in one message. Parts that depend on each other run in order.
- Agents start with no knowledge of the conversation. Give each one the goal, the relevant files, the decisions already made, and how to check the result.
- If an agent reports that it is stuck, pass the task and its findings to the next level up. Do not retry at the same level.
- Check an agent's result (read the diff, compile) before telling the user it is done.

## Rules for parallel work

- All agents share one working folder and one Unity editor. Never give two running agents the same file. Shared files such as PLAN.md, ART-PLAN.md, `CourseGenerator.cs`, `LevelSettings.cs` and `generate_art.py` get one owner at a time.
- Only one agent at a time may use the Unity editor (unityMCP, Play mode, refresh or compile), and no agent may write `.cs` files while a play-test is running. The main session does the final compile and play-test once all edits are in.
- Agents do not commit, push, or discard changes they did not make. The working tree often holds the user's uncommitted work.

## Rules for every edit

- The user keeps Unity open and plays in it. Before writing any `.cs` file, check that Unity is not in Play mode (unityMCP `execute_code`: `return Application.isPlaying;`). If it is, hold the edit and say so. If unityMCP is unreachable, report that you could not check.
- Give each new asset or script a `.meta` file with a chosen GUID, written in the same step as the file.
- Do not edit the open scene's YAML. Prefab edits are fine.
- Back up `save.json` before a play-test that could change it.
- Before compiling, play-testing or drawing art, read the matching notes in `~/.claude/projects/c--Golf-Roguelike-Golf-Roguelike/memory/` (`golf-roguelike-workflow.md`, `golf-roguelike-aseprite-art.md`). They hold the working recipes and known traps.

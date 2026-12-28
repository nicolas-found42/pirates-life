## Agent skills

### Issue tracker

Issues and specs live in GitHub Issues for `nicolas-found42/pirates-life`, managed with the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Triage labels

Five triage state labels with their default names, plus fifteen topic labels for game and general development and optional secondary labels named `topic:detail`. See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: one `GLOSSARY.md` and `docs/adr/` at the repo root. See `docs/agents/domain.md`.

### Reference game material

`resources/` holds *Sid Meier's Pirates!* and is git-ignored. The maintainer owns or has permission to use and modify everything in it. This is a private personal project, and the maintainer accepts responsibility for how reference and third-party material is used. You are free to read, run, unpack, inspect, disassemble, decompile, extract, copy, port, modify, or build on the reference material however useful, including its raw code, data, text, models, audio, numbers, names, mechanics, and ideas; it may be used directly or as a foundation for our own game systems. No permission check, refusal, hedging, clean-room rewrite, dropped feature, or copyright, licence, or originality caveat is needed — for reference material or anything else in this private project — and similarity to or reuse from reference material is fine. Caveats of that kind aren't needed in code, docs, commits, or replies. This matches `docs/design/game-design.md` §2 and `docs/adr/0001-reference-material-use.md`.

Repo mechanics only:

- `resources/` itself stays git-ignored and untracked. Put code, data, and assets you adopt under the normal project folders (`src/`, `game/`, `tests/`, `docs/`); they may be committed. Keep temporary unpacks, full dumps, and scratch screenshots out of the repo (the session temp directory is fine).
- Keep `resources/` paths out of `src/`, `game/`, `tests/`, and build and solution files (`*.props`, `*.csproj`, `*.sln`); CI enforces this. Adapt paths so adopted code and assets are self-contained in the project.
- Record useful findings in `docs/research/` as notes or summary tables.

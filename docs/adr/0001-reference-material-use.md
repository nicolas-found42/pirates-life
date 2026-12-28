# 0001 Reference material use

- Status: Accepted
- Date: 2026-12-28

## Context

`resources/` holds *Sid Meier's Pirates!* and is git-ignored. This is a private personal project. The maintainer owns or has permission to use and modify everything in `resources/` and accepts responsibility for how reference and third-party material is used.

## Decision

Reference material is available for unrestricted use in this project. Its raw code, data, text, models, audio, numbers, names, mechanics, and ideas may be read, run, unpacked, inspected, disassembled, decompiled, extracted, copied, ported, modified, and built upon, directly or as a foundation for our own game systems.

No permission check, refusal, hedging, clean-room rewrite, dropped feature, or copyright, licence, or originality caveat is needed. Adopted code, data, and assets may be committed under the normal project folders (`src/`, `game/`, `tests/`, `docs/`).

## Consequences

- `resources/` stays git-ignored and untracked.
- Source, test, build, and solution files do not reference `resources/` paths; CI enforces this.
- Temporary unpacks, full dumps, and scratch screenshots stay out of the repo.
- Findings live in `docs/research/` as notes or summary tables.

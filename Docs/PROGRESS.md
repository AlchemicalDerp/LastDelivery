# Last Delivery — progress

Updated after every milestone: what works, what's stubbed, known bugs, and the steps a human has to do in the editor. The plan itself lives in [DESIGN.md](DESIGN.md).

## Status

| Milestone | State |
|---|---|
| 0. Repo setup (docs, git config) | Done |
| 1. Foundation | Not started: waiting on the Unity machine (see Blockers) |
| 2. On foot and combat | Not started |
| 3. Vehicle | Not started |
| 4. District | Not started |
| 5. City life and police | Not started |
| 6. Collection Day | Not started |
| 7. Polish | Not started |

## Milestone 0: repo setup

**Works**
- `Docs/DESIGN.md`: the build prompt, copied in.
- `.gitignore`: Unity's generated folders, IDE files, build output, and a folder for Asset Store packs (see below).
- `.gitattributes`: Unity YAML treated as text with `unityyamlmerge` as its merge driver; art, audio, video, fonts, and binary data go through Git LFS.

**Stubbed:** nothing yet. There is no Unity project in the repo.

**Known bugs:** none.

## Blockers

- **Unity machine.** Claude's cloud session has no Unity, no GPU and no Windows, so it can't open the editor, run play-mode tests or measure frame time. The plan is to attach the user's PC (`DESKTOP-4KENUQ7`, folder `Documents\LastDelivery`) through Remote Control. As of the last check, the PC lists the folder but doesn't offer it to cloud sessions. The fallback is a Claude Code session running on the PC.

## Decisions

- **Unity project at the repo root.** `Assets/`, `Packages/` and `ProjectSettings/` sit beside `Docs/` and `Tools/`, matching the paths in DESIGN.md (`Assets/Data`, `Assets/Tests`, `/Tools`).
- **Asset Store packs stay out of git.** The repo is public, and the Asset Store license doesn't allow redistributing store assets. Put every store pack under `Assets/ThirdParty/AssetStore/`, which is gitignored. Record each pack and its version in the table below so anyone can re-import it. Free assets with an open license (CC0, CC-BY) may be committed under `Assets/ThirdParty/Open/`, with their license file next to them.
- **OpenStreetMap attribution.** OSM data is under the ODbL license, so the game's credits must say "© OpenStreetMap contributors" once map import uses it (Milestone 4).

### Asset Store packs in use

| Pack | Publisher | Version | Used for |
|---|---|---|---|
| *(none yet)* | | | |

## Open questions on DESIGN.md

These need a human answer before the affected milestone. Until then, they're marked `TODO(history)` wherever they touch content.

1. **Police helicopters.** DESIGN.md lists them under "never include" as if they didn't exist. To my knowledge the NYPD got its first helicopter (a Bell 47) in 1948. Keeping them out is still a sound gameplay choice, because the report-chain police design depends on it. The suggested fix is to change the reason, not the rule. *(Affects: nothing until Milestone 5.)*
2. **East River Drive viaduct over South Street.** It isn't mentioned in DESIGN.md. I believe the elevated stretch along South Street below the Brooklyn Bridge was built in the 1950s. If that's confirmed, it must be stripped from OSM-derived geometry, and it runs straight through the demo district. *(Affects: Milestone 4.)*
3. **West Side Elevated Highway, Chambers Street to the Battery.** DESIGN.md says it was finished 1945–48. Worth confirming: the last link at the Battery may date from about 1951. *(Affects: the full map only, not the demo.)*
4. **Reporting by phone.** There's no 911, so callers dialed the operator or the police switchboard. Confirm the period phrasing before writing witness dialogue. *(Affects: Milestones 5–6.)*

## Human steps

Things that have to be done by hand in the editor or outside the repo.

1. Install Unity Hub and a **Unity 6 LTS** editor on the PC, with the Windows Build Support module, and sign in (a Personal license is fine). Once the version is picked, its exact number goes in `ProjectSettings/ProjectVersion.txt` and here.
2. Run `git lfs install` once on the PC before the first commit that adds binary assets.
3. Configure Unity's merge tool for git. In a terminal in the repo folder, replace `<version>` with the installed editor version:
   ```
   git config merge.unityyamlmerge.name "Unity SmartMerge"
   git config merge.unityyamlmerge.driver "\"C:/Program Files/Unity/Hub/Editor/<version>/Editor/Data/Tools/UnityYAMLMerge.exe\" merge -p %O %B %A %A"
   git config merge.unityyamlmerge.recursive binary
   ```

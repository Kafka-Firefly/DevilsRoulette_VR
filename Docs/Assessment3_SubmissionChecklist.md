# Assessment 3 — submission checklist

## Implemented in the project

- [x] A focused, single-player roulette-shotgun mini-game with a clear objective: hit the target when the live round appears.
- [x] Start state: picking up the shotgun starts a run.
- [x] Challenge: one live round is shuffled among six chambers; empty chambers keep the run going.
- [x] End state: a live hit wins, a live miss loses, and the world-space display shows the result. Releasing and picking up starts another run.
- [x] Multimodal feedback: visible tracer and muzzle flash, target flash and bullet mark, shot and impact audio, and controller haptics.
- [x] Local Windows player build and automated win, loss, grab/release checks pass. See `Logs/CompleteWinTest.log`, `Logs/CompleteLoseTest.log`, and `Logs/CompleteKeyboardTest.log` (generated locally; not committed).
- [x] Quest APK built and checked for ZIP integrity, Android manifest, VR launch activity, ARM64 libraries, and APK signature.
- [ ] Add an accessibility and comfort options menu and verify its options on the headset without regressions.
- [ ] Measure performance on the target device against its refresh-rate target; record the effect of any optimization.

## Required real-device work

- [ ] Install version 2 of `Builds/ThePit.apk` on a Quest and verify launch into VR, controller tracking and visibility, grab, aim, empty shot, live hit, live miss, replay, audio, and haptics.
- [ ] Check comfort, reach, legibility, and performance on the headset. The desktop simulator cannot verify these.
- [ ] Record a 3–5 minute video through the headset showing the application running, the objective, a complete run, the result, and a replay.

## User evaluation and report

The Assessment 3 brief asks for a repeat evaluation and comparison with Assessment 2 when this project extends that prototype. The sign-off checklist calls for 4+ peers, consent and duty-of-care procedures, appropriate instrument scores, verbatim notes, coded observations, a ranked change list, and evidence that the priority findings changed the build. Do not fill this table with invented or simulated results. Follow the tutor-approved instruments and procedure.

| Participant code | Instrument scores | Observed issues / verbatim notes | Priority finding / resulting change |
| --- | --- | --- | --- |
| P01 |  |  |  |
| P02 |  |  |  |
| P03 |  |  |  |
| P04 |  |  |  |
| P05 (optional) |  |  |  |

Write a fresh 2,500–3,000 word report after testing. Suggested structure:

1. Concept and rationale: describe the mini-game and what was carried forward from Assessment 2.
2. Design decisions: justify the objective, random chamber order, in-world interface, reach, comfort, and visual/audio/haptic feedback using module concepts.
3. Technical implementation: explain the Unity, XRI, OpenXR, interaction, feedback, and round-state implementation.
4. Evaluation method and findings: report participant procedure, SUS and SSQ results, observations, and any comparison with Assessment 2.
5. Critical reflection and further work: discuss limitations honestly and explain what the results changed.

## Local verification record

- Unity editor: `6000.3.28f1`.
- Windows player: build succeeded with zero build errors; automated win, miss, and keyboard grab/release checks passed.
- Quest APK: build succeeded with zero build errors and one non-blocking Unity diagnostics warning. `aapt` confirmed package `com.tus.devilsroulette.thepit`, min SDK 29, target SDK 35, Quest VR activity, and `arm64-v8a`; APK signature and ZIP integrity passed.
- Current Quest APK is Android version code 2. The interaction and rebuilt models were verified in a Windows player, including a direct-attach fallback with XRI selection unavailable; this does not replace headset verification.
- Device install: not run because no Android device was connected to ADB during verification.

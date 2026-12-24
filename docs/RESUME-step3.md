# Qound Step 3: resume summary (end of 2026-12-15)

- Repo: C:\Users\QeeB\Q-Ject\Qound\qound (qeeb-artdev/qound).
- main is at 17fcba3 and is pulled. No open PRs, and nothing uncommitted.
- Tests: 285 passed, 1 skipped (the opt-in device test). The Release build has 0 warnings.

## Done today
- #12 library-import: ClipLibrary with import, rename, volume, hotkey text, remove (with a deleteLater list), reorder, search, missing files, and the probe and file helpers.
- #13 engine-followups:
  - the "pressed again" rule (Restart by default);
  - clip position, duration and progress, and peak levels;
  - the fixed 48 kHz engine with one resampler per device.
- #14 library-view: the Library page (frames 7 to 9) with drag and drop, Add sounds, tiles, search, notes and Show list, and click-to-play.
  - Your hand test passed.
  - Your fix: another clip stops the playing one, and the same clip restarts.

## Docs to sync online
- behaviour-spec.md: "Add sounds" (2 places) and the new "Several clips" line.
- brief.md: the "Clip playback" row.

## Next, in order
1. library-actions: right-click menu (frame 10), rename, clip volume, Show in folder, Remove with confirm, drag to reorder, playing state (frames 11 and 14), now playing bar.
2. hotkeys-core, then hotkeys-app.
3. devices-core, then devices-dialog.
4. mixer-page, mic-voice, latency-harness.
5. native-rnnoise-ci, then nc-standard.
6. native-deepfilter-ci (spike first), then nc-high-quality and noise-test.
7. tray, then app-lifecycle.
8. settings-pages, then settings-mic-hotkeys.

## How we work
- Each PR is on its own branch, `feature/qeeb-s3-<name>`, made from an up-to-date main.
- I post the plan in the thread and wait for approval. Then I build, test, push and open the PR, and report.
- I merge (squash) only after "merge approved for #N" or after you tell me to. Then I pull main.
- Hand tests come to you as exact steps, and I wait for "tested".
- Push notifications go to your phone and computer for anything that needs you.
- Models: Sonnet for UI-only pieces, Opus for audio, hotkey and native ones.
  - I can't switch my own model, and the Sonnet helper was blocked by the permission check.
  - To use Sonnet, either switch the session to Sonnet in the model menu, or allow the "Agent" action when it's asked.

## To restart
Write "resume step 3" in the thread. I'll check git and the PRs, then post the library-actions plan.

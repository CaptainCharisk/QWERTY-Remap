# Changelog

## v0.1.4
- MIDI converter: every note, chord and empty slot is now separated by one space, in the sheet view, in *Copy sheet* and in the saved .txt (both notation styles).

## v0.1.3
- MIDI converter preview now uses the same piano sound as the web converter (a small built-in synth) instead of the Windows MIDI synth. Every note is its own voice, so repeated notes (i-i-i, .-.-.) no longer cut each other off.

## v0.1.2
- New built-in preset layout **Piano flow (preset)**, listed next to EK398. White notes run low to high, left to right, along the number row, the A row and the Z row (numpad included); every sharp sits on a row above, near the gap between its two white keys. The sharps of the highest octaves use leftover keys (Tab, Space, arrows, numpad 0 and the dot, some F-keys), because the keyboard has no free row above the Z row.

## v0.1.1
- MIDI converter: the sheet is now clickable tokens. The current token is highlighted while the preview plays, strained chords are amber, impossible chords red; click a token to start from there. Added a preview Speed setting.
- New 88-key piano view (A0-C8) on the Layout, Play and MIDI converter tabs, showing the computer key on every piano key; click a piano key to select its note.
- Version shown in the window title.
- Fixed a startup crash (key table initialisation order).

## v0.1.0
- First test version: remap editor with profiles, EK398 default layout, MIDI converter, Roblox key sending.

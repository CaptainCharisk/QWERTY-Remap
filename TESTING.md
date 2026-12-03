# Tester guide

Thanks for testing QWERTY-Remap! This takes about 15 minutes. You do not need to know anything about programming.

**Before you start:** read the *Download* and *Quick start* parts of the [README](README.md). Keep a way to stop the app handy: **Pause** key, or the **Stop** button with your mouse.

## Tell me about your setup

- Keyboard (brand/model, laptop or desktop, has a numpad? yes/no):
- Windows version:
- Roblox piano game you tried:

## Checklist

Copy this list into a new [Tester feedback](../../issues/new?template=tester_feedback.yml) issue and mark `[x]` for what worked, `[ ]` for what did not. Add a short note for anything that failed.

**Install**
- [ ] I downloaded the zip and started `QWERTY-Remap.exe` (note any Windows/antivirus warnings)
- [ ] The Play tab shows a keyboard picture and "Stopped"

**Playing**
- [ ] Start turns the status green; Stop (button) turns it off
- [ ] Pause key starts and stops the app
- [ ] In Roblox, `Space` plays a note (G1) and `a` plays another (F2)
- [ ] A black key (e.g. `q`, which is F♯2) sounds different from its neighbour — if not, did raising *Shift/Ctrl hold* to 15 fix it?
- [ ] Lowest notes (A0 = `F11`) and highest notes (C8 = Right arrow) work
- [ ] Numpad keys work (skip if no numpad)
- [ ] No letters or Enter leak into Roblox chat while running
- [ ] Pressing 3–4 keys at once plays all of them

**Layout editor**
- [ ] I picked a note, clicked *Assign key*, pressed a key, and the note moved there
- [ ] Assigning a key that was already used swapped the two notes
- [ ] *Save as…*, then restarting the app, kept my layout
- [ ] *Export…* then *Import…* worked
- [ ] *Reset to EK398 default* worked

**MIDI converter**
- [ ] I opened a `.mid` file and a sheet appeared
- [ ] Changing the difficulty changed the sheet and the stats line
- [ ] *Copy sheet* then pasting gave one long line
- [ ] *Play preview* played the song, lit up keys on the piano and keyboard, and highlighted the current token in the sheet
- [ ] Clicking a token in the sheet started the preview from there
- [ ] The sheet matched my own layout after I changed a key (the sheet updates when the layout changes)
- [ ] I could actually play a piece from the sheet in Roblox

**Overall**
- [ ] The instructions in the README were clear (note any step that confused you)
- [ ] Anything crashed or froze? Describe what you clicked just before.

## Reporting a bug

Open an [issue](../../issues/new/choose) and include: what you did, what you expected, what happened, your keyboard model and Windows version. A screenshot of the app is very helpful.

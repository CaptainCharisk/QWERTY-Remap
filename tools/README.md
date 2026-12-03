# tools

`gen_keytable.py` reads `ek398_layout.json` (the default note -> key table) and regenerates
`src/QwertyRemap/Core/KeyTable.g.cs` and `DefaultLayout.g.cs`.
Run it only if you change the default layout or the keyboard drawing: `python tools/gen_keytable.py`.

`gen_pianoflow.py` designs the "Piano flow" preset (needs `pip install scipy`) and writes `pianoflow_layout.json` and `src/QwertyRemap/Core/PianoFlowLayout.g.cs`. Run from the repo root: `python tools/gen_pianoflow.py`.

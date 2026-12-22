# Sampled instruments

The portable application ships with a local FluidR3 GM bank and MeltySynth. Open Add a layer and look for Sample. You can also assign a voice to an existing note layer in its instrument selector. Changing a voice preserves editable notes, clips and timing. Reopen older projects from a copy and check mix balance, since the seven instruments that previously used synth approximations now use recorded samples.

## Voice IDs for JSON and Codex

Use exact capitalization. The following IDs cover the 50 mapped presets. Use `tempu.exe instruments` to inspect the actual bank and program numbers. Each result includes an availability flag.

|Family|IDs|
|---|---|
|Keyboards|piano, brightPiano, keys, organ, churchOrgan, harpsichord, celesta, accordion, harmonica|
|Mallets|glockenspiel, vibraphone, marimba, xylophone|
|Guitars and plucked strings|guitar, steelGuitar, jazzGuitar, cleanGuitar, harp, banjo, koto|
|Bass|acousticBass, fingerBass, fretlessBass|
|Strings|violin, viola, cello, contrabass, strings, slowStrings, tremoloStrings, pizzicato|
|Brass|trumpet, trombone, tuba, frenchHorn, brass|
|Winds|sopranoSax, altoSax, reed, oboe, englishHorn, bassoon, clarinet, piccolo, flute, recorder, panFlute|
|Vocal and percussion|choir, timpani, kit|

The default piano is a Yamaha grand, keys is a Rhodes, guitar is nylon string, reed is tenor sax and organ is drawbar. Use acousticBass for upright-style parts. The original bass, kick, snare and hat voices remain synthesizers. For a sampled drum track choose kit. Common MIDI pitches include 36 for kick, 38 for snare, 42 and 46 for closed and open hats, 49 for crash and 51 for ride.

## Arranging with samples

Vary velocity and duration for accents, and add breathing space between wind phrases. Allow room at the end of a pattern for natural decay. The renderer cuts release tails at the pattern boundary. Use a longer period for lingering piano or harp chords. Reverb, pan, effects and automation remain editable. General MIDI samples do not model every playing technique, bow change or transition. The solo instruments are approximations of live performances.

## Replacing the bank

Set TEMPU_SOUNDFONT to the absolute path of a trusted, compatible GM SF2 file and restart TEMPU. Check the mapping with instruments before rendering. The program fails explicitly if a requested preset or bank is missing. It does not download sounds or substitute a synthesizer. A custom bank changes the sound of every matching program. Keep the same file across machines. The project does not embed it. Some specialized banks lack full pitch coverage or standard drum mappings. Only the distributed default has been tested.

See THIRD_PARTY_LICENSES.md for the exact package and attribution. See CLI.md for unattended composition and replay.

## Orchestral recordings

The Orchestral build includes 802 selected recordings from VSCO 2 Community Edition. A supported note layer has an articulation selector in the Sound rack. GM retains the FluidR3 sound. Choose a named technique for VSCO playback and offline export. The default for existing projects stays GM.

|Voice IDs|Recorded articulations|
|---|---|
|violin, strings, viola, cello|sustain, pizzicato, spiccato, tremolo|
|contrabass|sustain, pizzicato, spiccato, vibrato|
|frenchHorn|sustain, staccato, muted|
|trumpet|sustain, staccato, vibrato, muted, harmon|
|trombone, oboe, bassoon|sustain, staccato, vibrato|
|tuba, clarinet|sustain, staccato|
|flute|sustain, staccato, vibrato, expressive|

Strings selects the violin section. Violin and contrabass use solo recordings. Viola and cello use sections. Use natural registers. The engine transposes the nearest sampled note, uses recorded velocity layers where available and rotates repeated takes. Consecutive notes can change technique. An already sounding note continues with its original technique. Long sustains crossfade an interior portion of the recording. Short strokes use recorded attacks and decays. These samples do not provide recorded transitions between notes or fully modeled legato. 

The project retains the playing instructions. MIDI export retains pitches, velocities, timing and the underlying program, but ordinary MIDI players do not reconstruct the VSCO techniques. Use WAV or stems for the exact performance.

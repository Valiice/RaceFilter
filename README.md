# RaceFilter

Dalamud plugin that hides and mutes players by race and/or gender through a
rule list. Ships with one default rule: hide, chat-mute, and audio-mute all
Lalafells, with friends, party, alliance, and FC members exempt.

## Features

- Per-rule targeting: race and/or gender (either can be "Any")
- Per-rule effects: hide model+nameplate, hide chat, mute audio (voices + footsteps)
- Per-rule exemptions: friends, party, alliance, free company (exempt = fully restored)
- Pauses entirely in instanced duties
- Chat filtering works even for far-away senders via a persistent race cache
  (fills in as you encounter players; never-seen senders pass through)

## Usage

- `/racefilter` — open the config window
- `/racefilter toggle` — master on/off

## Build

`dotnet build` (needs Dalamud dev libs from XIVLauncher at
`%AppData%\XIVLauncher\addon\Hooks\dev\`, or `DALAMUD_HOME`).
Load `RaceFilter\bin\x64\Debug\RaceFilter.dll` as a dev plugin.

Design and plan: `docs/superpowers/`.

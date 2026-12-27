---
inclusion: fileMatch
fileMatchPattern: "**/release-notes.json,**/ReleaseNotes/**"
---

# Release Notes — Writing Rules and Proposal Flow

The release notes are shown to housemates in the Settings modal. They live in `Happie.Web/wwwroot/release-notes.json`. Read this file before every merge into `main` and before every commit directly to `main`, even when no matching file is open.

## Writing rules (MUST follow)

- A new feature gets one line that names the feature. Do not describe how it works.
- Combine bugfixes in one general note about fixed bugs. Give a single bugfix its own note only when it matters to housemates.
- Do not mention refactors, tests, build changes, dependency updates, or other internal changes.
- A version without a change that housemates notice gets no entry. Leave it out.
- Write from the housemate's point of view, in plain language, without technical terms.
- Every note has a Dutch text and an English text.

Examples:

- ✅ `{ "nl": "Donkere modus toegevoegd", "en": "Dark mode added" }`
- ✅ `{ "nl": "Diverse bugs opgelost", "en": "Various bugs fixed" }`
- ❌ `{ "nl": "Blazor-component herschreven met ModalShell", "en": "Rewrote Blazor component on ModalShell" }`

## Proposal flow (MUST follow)

Run this flow before every merge of a feature branch into `main` and before every commit directly to `main`.

1. Write a proposal with a suggested Dutch text and a suggested English text, following the writing rules.
2. Ask the user for a decision with `user_input` and exactly three choices:
   - Accept the suggested texts.
   - Supply different Dutch and English texts.
   - Skip the release note.
3. Act on the answer:
   - Accept: add a note with the suggested texts to `unreleased` as part of the merge or commit.
   - Different texts: add a note with the supplied texts to `unreleased` as part of the merge or commit.
   - Skip: add nothing.
4. When the user supplies a text for only one language, propose a translation for the other language and ask the user to confirm it before adding the note.
5. Always ask, including for changes that look internal. For an internal change, mark "skip" as the recommended choice, but still ask.
6. Never add a note without an explicit answer from the user.

## File mechanics

Shape of `release-notes.json`:

```json
{
  "unreleased": [
    { "nl": "Openbare gerechten toegevoegd", "en": "Public dishes added" }
  ],
  "releases": [
    {
      "version": "1.0.42",
      "date": "2026-01-05",
      "notes": [
        { "nl": "Donkere modus toegevoegd", "en": "Dark mode added" }
      ]
    }
  ]
}
```

- Write each note on its own line, so notes that two branches add rarely conflict.
- Add accepted notes only to `unreleased`. A note needs both `nl` and `en`, neither empty.
- Never write a version number into `unreleased`. The build pipeline stamps the version and date.
- Do not edit `releases` by hand. Only the pipeline and the one-time backfill change it.
- Dates are ISO 8601 (`yyyy-MM-dd`), and each version appears once.

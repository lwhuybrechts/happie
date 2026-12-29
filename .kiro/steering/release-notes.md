---
inclusion: fileMatch
fileMatchPattern: "**/release-notes.json,**/ReleaseNotes/**"
---

# Release Notes — Writing Rules and Proposal Flow

The release notes are shown to housemates in the Settings modal and, after an update, in the What's new modal. They live in `Happie.Web/wwwroot/release-notes.json`. Read this file before every merge into `main` and before every commit directly to `main`, even when no matching file is open.

A note has a short text and optional details. The short text is the overview. The details explain a note to a housemate who taps it. One rule set below covers both.

## Writing rules for the short text (MUST follow)

- A new feature gets one line that names the feature. The short text does not describe how it works. The details carry the explanation.
- Combine bugfixes in one general note about fixed bugs. Give a single bugfix its own note only when it matters to housemates.
- Do not mention refactors, tests, build changes, dependency updates, or other internal changes.
- A version without a change that housemates notice gets no entry. Leave it out.
- Write from the housemate's point of view, in plain language, without technical terms.
- Every note has a Dutch text and an English text.

## Writing rules for the details (MUST follow)

- Details are optional. Write them for a new feature or a change that needs a word of explanation.
- Say what the feature offers and what the housemate can now do. Describe the result for the housemate, not how the feature works internally.
- Keep them as short as the change allows. Usually that is one to three sentences. Write more only for a large or complicated change.
- The hard limit is 1000 characters per language. It is an upper bound, not a target. The build fails above it.
- A note that explains itself has no details. A general note about fixed bugs is the standard case.
- The rules for the short text about the housemate's point of view, plain language without technical terms, no internal changes, and a Dutch and an English text apply to the details too.
- Details are both present or both absent. Never write details for only one language.
- Details are plain text. Do not use markup.

## Examples

Short texts:

- ✅ `{ "nl": "Donkere modus toegevoegd", "en": "Dark mode added" }`
- ✅ `{ "nl": "Diverse bugs opgelost", "en": "Various bugs fixed" }`
- ❌ `{ "nl": "Blazor-component herschreven met ModalShell", "en": "Rewrote Blazor component on ModalShell" }`

Short texts with details (versions 1.0.133 and 1.0.132):

- ✅ Version 1.0.133:
  - Short text: `Release notes toegevoegd` / `Added release notes`
  - Details (nl): `In het instellingenscherm kun je nu zien welke functies er in elke versie van de app zijn toegevoegd.`
  - Details (en): `In the settings popup it's now possible to see what features were added in each app version.`
- ✅ Version 1.0.132 (a larger change, so the details are longer):
  - Short text: `Gerechten delen met andere huishoudens` / `Share dishes with other households`
  - Details (nl): `Gerechten kunnen nu worden gedeeld, zodat andere huishoudens ze kunnen vinden en naar hun eigen huishouden kunnen kopiëren. Je kunt ook verschillende versies van hetzelfde gerecht vergelijken en onderdelen van een recept overnemen, of het hele recept vervangen.`
  - Details (en): `Dishes can now be shared, so other households can find them and copy them to their household. It's also possible to compare different versions of the same dish, and copy over some parts of a recipe, or replace the entire recipe.`
- ❌ Details that describe the mechanism: `The release notes are loaded from a JSON file and rendered by a Blazor component.`

## Proposal flow (MUST follow)

Run this flow before every merge of a feature branch into `main` and before every commit directly to `main`.

1. Write a proposal with a suggested Dutch short text and a suggested English short text, following the writing rules for the short text.
2. Add suggested details in Dutch and English to the proposal, following the writing rules for the details. For a note that explains itself, propose no details and state in the proposal that this is intentional.
3. Ask the user for a decision with `user_input` and exactly three choices. **Put the full proposal in the `question` text of that `user_input` call**: the Dutch and English short text and the Dutch and English details (or the statement that there are none). The user sees only the question and the options, not your chat message, so a proposal written only in the chat is invisible to them. Never ask "Accept the suggested texts" without the texts in the question. The choices are the same with or without details, and the decision covers the short text and the details together:
   - Accept the suggested texts.
   - Supply different Dutch and English texts.
   - Skip the release note.
   When the `user_input` tool is not available in the session, ask in the chat instead. Put the same full proposal in the chat message, list the three choices as numbered options, mark the recommended choice, and let the user answer with the number. Do not commit or merge until the user has answered.
4. Act on the answer:
   - Accept: add a note with the suggested short texts and the suggested details to `unreleased` as part of the merge or commit. When no details were suggested, add the note without details.
   - Different texts: add a note with the supplied texts to `unreleased` as part of the merge or commit. Add only the details that the user supplied or confirmed. When the user supplied or confirmed none, add the note without details. Do not fill in suggested details that the user did not accept.
   - Skip: add nothing, no note and no details.
5. When the user supplies a text for only one language, for the short text or for the details, propose a translation for the other language and ask the user to confirm it before adding the note. This applies to details in the same way as to the short text.
6. Always ask, including for changes that look internal. For an internal change, mark "skip" as the recommended choice, but still ask.
7. Never add a note or details without an explicit answer from the user.

## File mechanics

Shape of `release-notes.json`:

```json
{
  "unreleased": [
    { "nl": "Openbare gerechten toegevoegd", "en": "Public dishes added", "nlDetails": "Je kunt nu gerechten van andere huishoudens vinden en kopiëren.", "enDetails": "You can now find dishes from other households and copy them." },
    { "nl": "Diverse bugs opgelost", "en": "Various bugs fixed" }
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

- Write each note on its own line, including its details, so notes that two branches add rarely conflict.
- Add accepted notes only to `unreleased`. A note needs both `nl` and `en`, neither empty.
- Details are the optional properties `nlDetails` and `enDetails`, written after `en` on the same line. A note has either both or neither. Both must be non-empty and at most 1000 characters. A note without details has no details property at all.
- Never write a version number into `unreleased`. The build pipeline stamps the version and date and keeps the details with their note.
- Do not edit `releases` by hand. Only the pipeline changes it, except for two one-time backfills: the version backfill and the Details_Backfill. The Details_Backfill adds only approved details to existing notes and leaves short texts, versions and dates unchanged.
- Dates are ISO 8601 (`yyyy-MM-dd`), and each version appears once.

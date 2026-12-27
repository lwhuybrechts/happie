# Requirements Document

## Introduction

Happie shows its app version in the About section of the Settings_Modal. This feature makes that version a link that shows an overview of earlier versions with brief release notes, inside the Settings_Modal with a back button. On the desktop layout, the version moves back to the sidebar, centered between the avatar and the settings button, and the link opens the Settings_Modal on the release notes view. On mobile, the version stays in the Settings_Modal, because the main layout has no room for it. The notes are concise and written from the housemate's point of view. A version with nothing worth mentioning is left out.

The notes live in a static, bilingual (Dutch and English) data file in the repository. With every merge or commit to `main`, the coding agent proposes a note in both languages, and the user accepts it, replaces it, or skips it. Accepted notes go into an `Unreleased` section. During the build, the pipeline turns that section into a Release_Note_Entry for the new App_Version, so no version number is needed when the line is written. After a successful deployment, the pipeline commits the stamped file back to `main`, so that the notes are not stamped twice. A one-time backfill produces the entries for earlier versions from the GitHub Actions history, and the user reviews it before it is accepted. The writing rules are recorded in a steering document.

Out of scope: marking notes as unread, a "What's new" prompt after an update, a separate release notes page or route, and any backend API for the notes.

## Glossary

- **Happie_App**: The Blazor WebAssembly PWA (`Happie.Web`).
- **Settings_Modal**: The `SettingsModal` component, built on `ModalShell`.
- **About_Section**: The section of the Settings_Modal that shows the App_Version on the Mobile_Layout.
- **Sidebar**: The `Sidebar` component, the navigation panel of the Desktop_Layout.
- **Desktop_Layout**: The layout used at a viewport width of 641 pixels or more, with the Sidebar.
- **Mobile_Layout**: The layout used at a viewport width below 641 pixels, with the mobile header and bottom navigation.
- **Version_Link**: The App_Version shown as text that looks like a link and opens the Release_Notes_View.
- **App_Version**: The version string stamped into `appsettings.json` during the build, formed as the content of `version.txt`, a dot, and the GitHub Actions run number. A local development build has the App_Version `1.0.0`.
- **Release_Notes_View**: The view inside the Settings_Modal that lists the Release_Note_Entry items, with a back button.
- **Release_Notes_File**: The static JSON file in `Happie.Web/wwwroot` that holds the Release_Note_Entry items and the Unreleased_Section.
- **Release_Note_Entry**: A record in the Release_Notes_File with an App_Version, a release date, and one or more notes, each note with a Dutch and an English text.
- **Unreleased_Section**: The part of the Release_Notes_File that holds notes for changes not yet released, without an App_Version.
- **Stamping_Script**: The script run by the Build_Pipeline that converts the Unreleased_Section into a Release_Note_Entry.
- **Build_Pipeline**: The GitHub Actions workflow in `.github/workflows/deploy.yml`.
- **Backfill**: The one-time creation of Release_Note_Entry items for earlier App_Version values from the GitHub Actions history.
- **Writing_Rules**: The steering document that defines how release notes are written.
- **Guest_Session**: A session of a guest housemate, with limited access.
- **Coding_Agent**: The AI assistant that works in the repository for the user, such as Kiro.
- **Release_Note_Proposal**: A suggested note, with a Dutch text and an English text, that the Coding_Agent shows to the user for a decision before a merge or commit to `main`.

## Requirements

### Requirement 1: Open the release notes from the version number

**User Story:** As a housemate, I want to tap the version number, so that I can see what changed in earlier versions.

#### Acceptance Criteria

1. WHILE the Mobile_Layout is shown, THE About_Section SHALL display the App_Version as a Version_Link.
2. WHILE the Desktop_Layout is shown, THE Settings_Modal SHALL NOT display the App_Version in the About_Section.
3. WHILE the Desktop_Layout is shown, THE Sidebar SHALL display the App_Version as a Version_Link, horizontally centered between the avatar and the settings button in the bottom row of the Sidebar.
4. WHEN the user activates the Version_Link in the About_Section, THE Settings_Modal SHALL replace its content with the Release_Notes_View.
5. WHEN the user activates the Version_Link in the Sidebar, THE Settings_Modal SHALL open with the Release_Notes_View shown.
6. WHEN the Release_Notes_View is shown, THE Settings_Modal SHALL display a back button and the title "Release notes" in the active language.
7. WHEN the user activates the back button, THE Settings_Modal SHALL show the settings content again.
8. WHEN the Settings_Modal is closed and opened with the settings button, THE Settings_Modal SHALL show the settings content, not the Release_Notes_View.
9. WHILE the Release_Notes_View is shown, THE Settings_Modal SHALL hide the logout button.
10. WHILE a Guest_Session is active, THE Happie_App SHALL allow the user to open the Release_Notes_View from the Version_Link.
11. THE Version_Link SHALL have an accessible name that states it opens the release notes.
12. THE Version_Link SHALL look like a text link and SHALL NOT look like a radio button or an action button.

### Requirement 2: Display the release notes

**User Story:** As a housemate, I want a short list of changes per version, so that I can see what is new without reading technical details.

#### Acceptance Criteria

1. THE Release_Notes_View SHALL list the Release_Note_Entry items in descending order of App_Version, with the newest first.
2. THE Release_Notes_View SHALL show for each Release_Note_Entry the App_Version, the release date, and the notes.
3. THE Release_Notes_View SHALL show each note in the language that is active in the Happie_App.
4. WHEN the user changes the language, THE Release_Notes_View SHALL show the notes in the new language without a reload.
5. THE Release_Notes_View SHALL format the release date according to the active language.
6. WHILE the Release_Notes_File contains no Release_Note_Entry, THE Release_Notes_View SHALL show a message that there are no release notes yet.
7. THE Release_Notes_View SHALL NOT show the Unreleased_Section.
8. WHILE the Release_Notes_View contains more content than fits, THE Release_Notes_View SHALL scroll within the Settings_Modal body.

### Requirement 3: Load the release notes

**User Story:** As a housemate, I want the release notes to be available without a network connection, so that I can read them at any time.

#### Acceptance Criteria

1. WHEN the Release_Notes_View is opened, THE Happie_App SHALL load the Release_Notes_File from its own static files.
2. THE Service Worker SHALL cache the Release_Notes_File, so that it is available while the device is offline.
3. WHILE the Release_Notes_View is loading the Release_Notes_File, THE Release_Notes_View SHALL show a loading indicator according to the loading strategy conventions.
4. IF the Release_Notes_File cannot be loaded or parsed, THEN THE Release_Notes_View SHALL show an error message in the active language and keep the back button available.
5. IF a Release_Note_Entry lacks a text for the active language, THEN THE Release_Notes_View SHALL show the note in the other language.

### Requirement 4: Store the release notes

**User Story:** As a developer, I want the release notes in one reviewed data file, so that they are versioned together with the code.

#### Acceptance Criteria

1. THE Release_Notes_File SHALL contain the Unreleased_Section and a list of Release_Note_Entry items.
2. THE Release_Notes_File SHALL store each Release_Note_Entry with an App_Version, a release date in ISO 8601 format, and a list of notes with a Dutch text and an English text.
3. THE Release_Notes_File SHALL contain each App_Version in at most one Release_Note_Entry.
4. THE Happie_App and THE Stamping_Script SHALL read the Release_Notes_File through the same typed models, which live in the `Happie.Shared` project.
5. THE Release_Notes_File SHALL NOT contain a Release_Note_Entry without notes.

### Requirement 5: Decide on a release note with every merge

**User Story:** As a product owner, I want the coding agent to propose a release note whenever a change is merged or committed to main, so that I decide for every change what is mentioned and no note is added without my consent.

#### Acceptance Criteria

1. WHEN the user asks the Coding_Agent to merge a finished feature branch into `main`, THE Coding_Agent SHALL propose a Release_Note_Proposal before it performs the merge.
2. WHEN the user asks the Coding_Agent to commit a change directly to `main`, THE Coding_Agent SHALL propose a Release_Note_Proposal before it performs the commit.
3. THE Release_Note_Proposal SHALL contain a suggested Dutch text and a suggested English text, written according to the Writing_Rules.
4. WHEN the Coding_Agent presents a Release_Note_Proposal, THE Coding_Agent SHALL offer the user three choices: accept the suggested texts, supply different Dutch and English texts, or skip the release note.
5. WHEN the user accepts the suggested texts, THE Coding_Agent SHALL add a note with those texts to the Unreleased_Section as part of the merge or commit.
6. WHEN the user supplies different texts, THE Coding_Agent SHALL add a note with the supplied Dutch and English texts to the Unreleased_Section as part of the merge or commit.
7. WHEN the user chooses to skip the release note, THE Coding_Agent SHALL NOT add any note to the Unreleased_Section.
8. IF the user supplies a text for only one language, THEN THE Coding_Agent SHALL propose a translation for the other language and ask the user to confirm it before adding the note.
9. THE Coding_Agent SHALL ask the user for a decision on every merge or commit to `main`, including changes that appear to be internal, and SHALL NOT add a note without an explicit answer from the user.
10. THE Writing_Rules SHALL describe the behavior in criteria 5.1 to 5.9 so that the Coding_Agent reads it before merging or committing to `main`.
11. THE Unreleased_Section SHALL be part of the Release_Notes_File and SHALL be validated by the same typed models.
12. THE Release_Notes_File SHALL accept a note in the Unreleased_Section only with both a Dutch text and an English text.

### Requirement 6: Stamp the notes during the build

**User Story:** As a developer, I want the pipeline to turn the unreleased notes into a version entry, so that every released version with notable changes has an entry.

#### Acceptance Criteria

1. THE Build_Pipeline SHALL run the Stamping_Script after the tests have passed and before the publish of `Happie.Web`.
2. WHEN the Unreleased_Section contains notes, THE Stamping_Script SHALL create a Release_Note_Entry with the stamped App_Version, the date of the build in ISO 8601 format, and those notes.
3. WHEN the Stamping_Script has created a Release_Note_Entry, THE Stamping_Script SHALL empty the Unreleased_Section.
4. WHEN the Unreleased_Section contains no notes, THE Stamping_Script SHALL leave the Release_Notes_File unchanged.
5. WHEN the Stamping_Script has changed the Release_Notes_File, THE Build_Pipeline SHALL include the changed file in the published `Happie.Web` output.
6. IF the Release_Notes_File is invalid or cannot be parsed, THEN THE Stamping_Script SHALL exit with a non-zero exit code so that the Build_Pipeline fails.
7. IF the App_Version already has a Release_Note_Entry, THEN THE Stamping_Script SHALL exit with a non-zero exit code so that the Build_Pipeline fails.
8. WHEN the Stamping_Script has created a Release_Note_Entry, THE Stamping_Script SHALL keep all existing Release_Note_Entry items unchanged.
9. WHERE the Build_Pipeline runs for a `workflow_dispatch` event, THE Build_Pipeline SHALL stamp the Release_Notes_File in the same way as for a push to `main`.

### Requirement 7: Commit the stamped notes back to the repository

**User Story:** As a developer, I want the stamped entries to be committed back to the repository, so that the next build contains the full history and does not stamp the same notes twice.

#### Acceptance Criteria

1. WHEN the Stamping_Script has changed the Release_Notes_File and the deployment has succeeded, THE Build_Pipeline SHALL commit the changed file to `main`.
2. THE Build_Pipeline SHALL mark the commit so that it does not start a new run of the Build_Pipeline.
3. THE Build_Pipeline SHALL commit only the Release_Notes_File.
4. WHEN the Stamping_Script has not changed the Release_Notes_File, THE Build_Pipeline SHALL NOT create a commit.
5. IF a deployment fails, THEN THE Build_Pipeline SHALL NOT commit the stamped Release_Notes_File.
6. IF the commit to `main` fails because `main` has changed since the build started, THEN THE Build_Pipeline SHALL apply the stamped Release_Note_Entry again to the latest Release_Notes_File on `main`, removing only the notes that were stamped from the Unreleased_Section, and retry once, and otherwise fail the commit step without undoing the deployment.
7. THE Build_Pipeline SHALL request write access to repository contents only for the job that commits the file.

### Requirement 8: Writing rules

**User Story:** As a developer, I want clear rules for writing release notes, so that every note is concise and consistent.

#### Acceptance Criteria

1. THE Writing_Rules SHALL be stored as a steering document in `.kiro/steering`.
2. THE Writing_Rules SHALL state that a new feature is mentioned in one line that names the feature and does not describe how it works.
3. THE Writing_Rules SHALL state that bugfixes are combined in a general note about fixed bugs, unless a single bugfix is important to housemates.
4. THE Writing_Rules SHALL state that a version without a change that is noticeable to housemates has no Release_Note_Entry.
5. THE Writing_Rules SHALL state that refactors, tests, build changes, dependency updates and other internal changes are not mentioned.
6. THE Writing_Rules SHALL state that notes are written from the housemate's point of view, in plain language, without technical terms.
7. THE Writing_Rules SHALL state that every note has a Dutch and an English text.
8. THE steering index in `project-context.md` SHALL list the Writing_Rules with the condition under which it is loaded.

### Requirement 9: Backfill earlier versions

**User Story:** As a product owner, I want release notes for the earlier versions, so that the overview is complete from the start, and I want to review them first.

#### Acceptance Criteria

1. WHEN the Backfill runs, THE Backfill SHALL determine the earlier App_Version values from the runs of the Build_Pipeline on GitHub.
2. THE Backfill SHALL consider only runs that finished successfully and deployed to production.
3. THE Backfill SHALL determine the changes of an App_Version from the commits and pull requests between its commit and the commit of the previous App_Version that was deployed.
4. THE Backfill SHALL write the notes according to the Writing_Rules.
5. WHEN a version contains no change that is worth mentioning according to the Writing_Rules, THE Backfill SHALL leave that version out of the Release_Notes_File.
6. THE Backfill SHALL produce a review document that lists each App_Version with its date, its notes, and the commits that it is based on, and that lists the skipped versions with a reason.
7. THE Backfill SHALL NOT add the Release_Note_Entry items to the Release_Notes_File that the Happie_App ships until the user has reviewed the review document.
8. WHEN the user gives feedback on the review document, THE Backfill SHALL update the notes and the skipped versions accordingly.
9. IF the GitHub history cannot be read, THEN THE Backfill SHALL report the failure and make no change to the Release_Notes_File.

### Requirement 10: Localization and project documentation

**User Story:** As a maintainer, I want the new UI strings and components to follow the project conventions, so that the code base stays consistent.

#### Acceptance Criteria

1. THE Happie_App SHALL define every new UI string in both `AppStrings.resx` and `AppStrings.en.resx`.
2. THE Release_Notes_View SHALL be implemented on the existing `ModalShell` frame of the Settings_Modal and SHALL NOT open a second dialog.
3. WHEN a component is added for the Release_Notes_View, THE `project-context.md` component table SHALL list that component.
4. THE `project-context.md` description of the Settings_Modal SHALL mention the release notes view, the Version_Link, and that the Settings_Modal shows the Version_Link only on the Mobile_Layout.
5. THE `project-context.md` SHALL describe the Version_Link in the Sidebar between the avatar and the settings button.

### Requirement 11: Remove the feature prompt file

**User Story:** As a developer, I want the feature prompt file removed once the feature is implemented, without losing its content, so that the prompt folder only holds work that is still open.

#### Acceptance Criteria

1. WHEN the feature is implemented, THE Coding_Agent SHALL delete `.kiro/specs/feature-prompts/release-notes.md`.
2. THE Coding_Agent SHALL delete the prompt file only when the file is part of a commit in the Git history.
3. IF the prompt file is not part of a commit in the Git history, THEN THE Coding_Agent SHALL ask the user to commit it before it deletes the file.
4. THE Coding_Agent SHALL NOT delete the prompt file before the other requirements of this feature are implemented.

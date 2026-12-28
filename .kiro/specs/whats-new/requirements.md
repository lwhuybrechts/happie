# Requirements Document

## Introduction

This feature builds on the `release-notes` and `version-tracking` specs. It adds two things.

First, a release note can carry Note_Details: a short explanation, usually one to three sentences, that tells a housemate what the change offers. The short note stays the overview. A housemate who wants to know more activates a note in the Release_Notes_View, and the Note_Details expand below it. The Writing_Rules are revised as one set for short texts and details, the Coding_Agent proposes the Note_Details together with the short note, and the user accepts, replaces, or skips them as part of the same decision. The stamping and commit-back pipeline keeps the Note_Details with their note. A one-time Details_Backfill drafts Note_Details for the existing releases from the Git history, and the user reviews them before they are accepted.

Second, when a housemate returns to the Happie_App and a newer App_Version is loaded than the one the housemate used before, the Happie_App shows the Whats_New_Modal. The modal reuses the Release_Notes_View, shows only the versions that are new to the housemate, and shows the Note_Details of those versions already expanded. A "Show previous versions" button reveals the older versions. A hint tells the housemate where to open the release notes again.

The version that the housemate used before is the Reported_Version that the `version-tracking` feature already stores on the Housemate_Record. The Version_Report_Endpoint returns it in its response, before the new version overwrites it. No second record of the last seen version is kept. The version report moves from the login page to the Session_Start in the main layout, so it also runs when the app starts on a deep link or is reloaded on another page. The Whats_New_Modal then appears whenever the report replaces the Reported_Version with a higher App_Version that has release notes in between. This changes the response of the Version_Report_Endpoint compared to `version-tracking` (criteria 1.2 and 3.2 there): a report with a Production_Version now returns status 200 with the previous version instead of 204. Because the Reported_Version exists for housemates that have used the app before, the modal can appear on the first start after this feature is deployed.

Guests are not tracked by `version-tracking`, so they have no Reported_Version and do not see the Whats_New_Modal.

Out of scope: marking individual notes as unread, a badge on the version number, a Whats_New_Modal for guests, tracking versions per device, and changes to the `.github/workflows/deploy.yml` file itself.

## Glossary

- **Happie_App**: The Blazor WebAssembly PWA (`Happie.Web`).
- **App_Version**: The version string stamped into `appsettings.json` during the build, shown by the Version_Link. A local development build has the App_Version `1.0.0`.
- **Production_Version**: Any App_Version that is not `1.0.0`.
- **Housemate_Record**: The record of a housemate in the Housemates table in Azure Table Storage, with the nullable `AppVersion` column.
- **Reported_Version**: The App_Version that the Housemate_Record holds before the current session's version report overwrites it. It is null when the housemate never reported a version.
- **Version_Report_Endpoint**: The backend endpoint `PUT /api/housemates/version` of the `version-tracking` feature.
- **Version_Tracker**: The client component `VersionTracker` that sends the version report once per app lifecycle at the Session_Start.
- **App_Lifecycle**: One load of the Happie_App in the browser, from the start of the WebAssembly app until a full page reload or until the app is closed. A new App_Version can only become active at the start of an App_Lifecycle.
- **Main_Layout**: The `MainLayout` component, used by every page except the login page.
- **Session_Start**: The first render of the Main_Layout in an App_Lifecycle while a housemate is signed in. This covers a fresh login, a return visit through `/`, an app start on a deep link such as a push notification link, and a reload on any page. This definition replaces the definition of `version-tracking`.
- **Release_Notes_File**: The static JSON file `Happie.Web/wwwroot/release-notes.json` with the Unreleased_Section and the Release_Note_Entry items.
- **Release_Note_Entry**: A record in the Release_Notes_File with an App_Version, a release date, and one or more notes, each with a Dutch and an English text.
- **Unreleased_Section**: The part of the Release_Notes_File that holds notes for changes that are not yet released.
- **Release_Notes_Models**: The typed models and validation in `Happie.Shared/ReleaseNotes` that read, write, and validate the Release_Notes_File.
- **Release_Notes_View**: The component that lists the Release_Note_Entry items. It is shown inside the Settings_Modal and inside the Whats_New_Modal.
- **Settings_Modal**: The `SettingsModal` component. It shows the Version_Link on the Mobile_Layout.
- **Version_Link**: The App_Version shown as a link that opens the Release_Notes_View.
- **Sidebar**: The `Sidebar` component, shown on the Desktop_Layout. It shows the Version_Link.
- **Desktop_Layout**: The layout used at a viewport width of 641 pixels or more.
- **Mobile_Layout**: The layout used at a viewport width below 641 pixels.
- **Guest_Session**: A session of a guest housemate, with limited access.
- **Note_Details**: An optional explanation of one note, of at most 1000 characters per language, with a Dutch text and an English text. It is plain text and is shown only when the user expands the note.
- **Details_Toggle**: The control in the Release_Notes_View that shows a note that has Note_Details and expands or collapses those Note_Details.
- **New_Entries**: The Release_Note_Entry items whose App_Version is higher than the Reported_Version and not higher than the current App_Version.
- **Previous_Entries**: The Release_Note_Entry items whose App_Version is not higher than the Reported_Version.
- **Whats_New_Modal**: The Settings_Modal opened in its What's new view, which the Happie_App shows after an update. It contains the Release_Notes_View with the New_Entries, a Previous_Versions_Button, a Where_To_Find_Hint, and a close button. It is not a separate dialog component.
- **Previous_Versions_Button**: The button in the Whats_New_Modal labelled "Show previous versions" in the active language.
- **Where_To_Find_Hint**: The text in the Whats_New_Modal that tells the user where to open the release notes again.
- **Whats_New_Check**: The check that the Happie_App runs at the Session_Start to decide whether to show the Whats_New_Modal.
- **Writing_Rules**: The steering document `.kiro/steering/release-notes.md` that defines how release notes are written and how the Coding_Agent proposes them.
- **Coding_Agent**: The AI assistant that works in the repository for the user, such as Kiro.
- **Release_Note_Proposal**: A suggested note, with a Dutch text and an English text and optionally Note_Details, that the Coding_Agent shows to the user for a decision before a merge or commit to `main`.
- **Stamping_Script**: The console tool `Happie.ReleaseNotesTool` with the commands `stamp` and `apply`, run by the Build_Pipeline.
- **Entry_File**: The JSON file that the `stamp` command writes with the stamped Release_Note_Entry and that the `apply` command reads in the commit-back job.
- **Build_Pipeline**: The GitHub Actions workflow in `.github/workflows/deploy.yml`.
- **Details_Backfill**: The one-time drafting of Note_Details for the notes of existing Release_Note_Entry items from the Git history.
- **Details_Review_Document**: The document that lists each existing note with its proposed Note_Details for the user's review during the Details_Backfill.

## Requirements

### Requirement 1: Show the details of a note

**User Story:** As a housemate, I want to tap a note to read a bit more about it, so that I understand what a new feature offers without the overview becoming long.

#### Acceptance Criteria

1. WHEN a note has Note_Details, THE Release_Notes_View SHALL show that note as a Details_Toggle with a visible indicator that it can be expanded.
2. WHEN a note has no Note_Details, THE Release_Notes_View SHALL show that note as plain text without a Details_Toggle.
3. WHEN the Release_Notes_View is shown in the Settings_Modal, THE Release_Notes_View SHALL show every Details_Toggle collapsed.
4. WHEN the user activates a collapsed Details_Toggle, THE Release_Notes_View SHALL show the Note_Details below that note and change the indicator to show that the note is expanded.
5. WHEN the user activates an expanded Details_Toggle, THE Release_Notes_View SHALL hide the Note_Details of that note.
6. WHEN the user expands or collapses a Details_Toggle, THE Release_Notes_View SHALL keep the other notes in their current state.
7. THE Details_Toggle SHALL be operable with the keyboard and SHALL expose its expanded or collapsed state to assistive technology.
8. THE Release_Notes_View SHALL show the Note_Details in the language that is active in the Happie_App.
9. WHEN the user changes the language, THE Release_Notes_View SHALL show the Note_Details in the new language without a reload.
10. IF a note has Note_Details with an empty text for the active language, THEN THE Release_Notes_View SHALL show the Note_Details in the other language.
11. THE Release_Notes_View SHALL show the Note_Details as plain text and SHALL NOT interpret markup in it.
12. WHILE a Guest_Session is active, THE Release_Notes_View SHALL allow the user to expand and collapse Note_Details.

### Requirement 2: Store the details of a note and keep them through stamping and commit-back

**User Story:** As a developer, I want the details stored with the note in the same data file, so that they are versioned, stamped, and committed together with the note.

#### Acceptance Criteria

1. THE Release_Notes_Models SHALL accept Note_Details on each note in the Unreleased_Section and in each Release_Note_Entry.
2. THE Release_Notes_Models SHALL treat a Release_Notes_File without any Note_Details as valid.
3. IF a note has Note_Details with an empty or whitespace-only Dutch or English text, THEN THE Release_Notes_Models SHALL report the file as invalid.
4. IF a note has Note_Details with a Dutch or English text longer than 1000 characters, THEN THE Release_Notes_Models SHALL report the file as invalid.
5. WHEN the Release_Notes_File is written and read again, THE Release_Notes_Models SHALL return every note with the same Note_Details as before.
6. WHEN a note has no Note_Details, THE Release_Notes_Models SHALL write that note without any details property.
7. THE Release_Notes_Models SHALL write each note, including its Note_Details, on one line.
8. WHEN the Stamping_Script moves notes from the Unreleased_Section into a Release_Note_Entry, THE Stamping_Script SHALL keep the Note_Details of every note unchanged.
9. WHEN the Stamping_Script applies a stamped Release_Note_Entry to the latest Release_Notes_File, THE Stamping_Script SHALL remove a note from the Unreleased_Section only when both its texts and its Note_Details equal those of a stamped note.
10. WHEN the `stamp` command writes the Entry_File, THE Stamping_Script SHALL include the Note_Details of every note in the Entry_File.
11. WHEN the `apply` command reads an Entry_File, THE Stamping_Script SHALL add the Release_Note_Entry to the Release_Notes_File with the Note_Details from the Entry_File.
12. IF the Release_Notes_File contains invalid Note_Details, THEN THE Stamping_Script SHALL exit with a non-zero exit code on the `stamp` and the `apply` command so that the Build_Pipeline fails.

### Requirement 3: Propose details with every release note

**User Story:** As a product owner, I want the coding agent to propose the details together with the short note, so that I decide on both in one step.

#### Acceptance Criteria

1. WHEN the Coding_Agent presents a Release_Note_Proposal for a new feature, THE Coding_Agent SHALL include suggested Note_Details with a Dutch text and an English text.
2. WHEN the Coding_Agent presents a Release_Note_Proposal for a note that explains itself, such as a general note about fixed bugs, THE Coding_Agent SHALL propose no Note_Details and SHALL state that this is intentional.
3. THE Coding_Agent SHALL offer the same three choices for a Release_Note_Proposal that has Note_Details as for one without: accept the suggested texts, supply different texts, or skip the release note.
4. WHEN the user accepts the suggested texts, THE Coding_Agent SHALL add the note with its suggested Note_Details to the Unreleased_Section.
5. WHEN the user supplies different texts, THE Coding_Agent SHALL add the note with the Note_Details that the user supplied or confirmed, and without Note_Details when the user supplied or confirmed none.
6. IF the user supplies Note_Details for only one language, THEN THE Coding_Agent SHALL propose a translation for the other language and ask the user to confirm it before adding the note.
7. WHEN the user chooses to skip the release note, THE Coding_Agent SHALL add no note and no Note_Details to the Unreleased_Section.
8. THE Coding_Agent SHALL NOT add Note_Details without an explicit answer from the user.

### Requirement 4: Revise the writing rules for short texts and details

**User Story:** As a developer, I want one consistent set of rules for the short text and the details of a note, so that the short notes stay short and the details stay brief and useful.

#### Acceptance Criteria

1. THE Writing_Rules SHALL be revised as a whole, so that the rules for the short text and the rules for the Note_Details do not contradict each other.
2. THE Writing_Rules SHALL state that the short text of a note stays one line that names the feature and does not describe how it works, and that the Note_Details carry the explanation.
3. THE Writing_Rules SHALL state that Note_Details tell the housemate what the feature offers and what they can now do, and that they are as short as the change allows: usually one to three sentences, and longer only for a large or complicated change.
4. THE Writing_Rules SHALL state that the existing rules about the housemate's point of view, plain language without technical terms, no internal changes, and a Dutch and an English text apply to the short text and to the Note_Details.
5. THE Writing_Rules SHALL state that Note_Details describe the result for the housemate and not how the feature works internally.
6. THE Writing_Rules SHALL state that a note that explains itself, such as a general note about fixed bugs, has no Note_Details.
7. THE Writing_Rules SHALL state that Note_Details are at most 1000 characters per language, and that this is a hard upper bound and not a target.
8. THE Writing_Rules SHALL include the short text and the Note_Details of the release notes of versions 1.0.133 and 1.0.132, as listed in the design, as examples.
9. THE Writing_Rules SHALL describe the proposal behavior in Requirement 3, so that the Coding_Agent reads it before merging or committing to `main`.
10. THE Writing_Rules SHALL describe the shape of a note with Note_Details in the file mechanics section.

### Requirement 5: Draft details for the existing releases

**User Story:** As a product owner, I want details for the notes that are already released, so that the overview is as helpful for earlier versions as for new ones, and I want to review them first.

#### Acceptance Criteria

1. WHEN the Details_Backfill runs, THE Details_Backfill SHALL draft Note_Details for each note of each existing Release_Note_Entry from the commits, the pull requests, and the feature specifications in `.kiro/specs` that belong to that version.
2. THE Details_Backfill SHALL write the Note_Details according to the Writing_Rules.
3. THE Details_Backfill SHALL use the Note_Details of version 1.0.133 and 1.0.132 that the user supplied, as listed in the design, with a proposed Dutch translation for each.
4. WHEN a note explains itself, THE Details_Backfill SHALL leave that note without Note_Details.
5. THE Details_Backfill SHALL produce a Details_Review_Document that lists for each version its date, each short note, the proposed Dutch and English Note_Details, and the sources that they are based on, and that lists the notes left without Note_Details with a reason.
6. THE Details_Backfill SHALL NOT change the Release_Notes_File until the user has reviewed the Details_Review_Document.
7. WHEN the user gives feedback on the Details_Review_Document, THE Details_Backfill SHALL update the proposed Note_Details accordingly.
8. WHEN the user has approved the Details_Review_Document, THE Details_Backfill SHALL add only the approved Note_Details to the matching notes in the Release_Notes_File and SHALL leave all short texts, versions, and dates unchanged.
9. IF the Git history or the feature specifications cannot be read, THEN THE Details_Backfill SHALL report the failure and make no change to the Release_Notes_File.

### Requirement 6: Return the previously reported version

**User Story:** As a housemate, I want the app to know which version I used before, so that it only shows me what changed since then, without storing the same fact twice.

#### Acceptance Criteria

1. WHEN the Version_Report_Endpoint receives a valid report with a Production_Version, THE Version_Report_Endpoint SHALL respond with status 200 and a body that contains the Reported_Version of the housemate as `previousVersion`.
2. WHEN the Version_Report_Endpoint receives a valid report with a Production_Version, THE Version_Report_Endpoint SHALL persist the reported App_Version on the Housemate_Record, as before.
3. IF the Housemate_Record has no Reported_Version, THEN THE Version_Report_Endpoint SHALL respond with status 200 and `previousVersion` set to null.
4. WHEN the Version_Report_Endpoint receives a report with the App_Version `1.0.0`, THE Version_Report_Endpoint SHALL respond with status 204 without a body and without persisting the value, as before.
5. THE Version_Report_Endpoint SHALL return the Reported_Version only of the housemate that the request headers identify.
6. THE Version_Report_Endpoint SHALL keep its validation errors, its not found error, and its authentication as defined by `version-tracking`.
7. THE `HousemateDto` SHALL NOT expose the Reported_Version, as before.
8. WHEN the Version_Tracker receives a response with status 200, THE Version_Tracker SHALL make the `previousVersion` value available to the Whats_New_Check.
9. IF the Version_Tracker skips the report, the report fails or times out, or the response has another status than 200, THEN THE Version_Tracker SHALL make no previous version available to the Whats_New_Check.
10. THE Version_Tracker SHALL keep its existing behavior: one report per App_Lifecycle, fire-and-forget without delaying rendering or navigation, no report offline, and a timeout of 10 seconds.
11. THE Happie_App SHALL use the Reported_Version as the only record of the version that the housemate used before and SHALL NOT store a separate last seen version.

### Requirement 7: Report the version at every session start

**User Story:** As a housemate, I want the app to register my version every time I start using it, however I open it, so that I see what is new whenever a newer version is loaded.

#### Acceptance Criteria

1. WHEN a Session_Start occurs, THE Happie_App SHALL ask the Version_Tracker to send the version report.
2. WHEN the app starts on a deep link, such as a push notification link, with a signed-in housemate, THE Happie_App SHALL treat the first render of the Main_Layout as a Session_Start.
3. WHEN the app is reloaded on any page of the Main_Layout with a signed-in housemate, THE Happie_App SHALL treat the first render of the Main_Layout as a Session_Start.
4. WHEN the user logs in on the login page and the Main_Layout renders for the first time in the App_Lifecycle, THE Happie_App SHALL treat that render as a Session_Start.
5. THE login page SHALL NOT send the version report itself.
6. WHILE the Version_Tracker has already started a report in the App_Lifecycle, THE Version_Tracker SHALL NOT send another report, also not after a switch of housemate or a new login, as in `version-tracking` requirement 2.
7. WHILE no housemate is signed in, THE Happie_App SHALL NOT send the version report.

### Requirement 8: When the modal appears

**User Story:** As a housemate, I want the update message to appear at a calm moment and only when something changed for me, so that it does not get in the way.

#### Acceptance Criteria

1. THE Happie_App SHALL run the Whats_New_Check at most once per App_Lifecycle.
2. WHEN a Session_Start occurs, THE Happie_App SHALL run the Whats_New_Check.
3. WHILE the report of the Version_Tracker is still in progress, THE Whats_New_Check SHALL wait for the result without blocking page rendering or navigation.
4. WHILE the login page is shown, THE Happie_App SHALL NOT run the Whats_New_Check.
5. WHILE a Guest_Session is active, THE Happie_App SHALL NOT show the Whats_New_Modal.
6. IF no previous version is available to the Whats_New_Check, THEN THE Happie_App SHALL NOT show the Whats_New_Modal.
7. IF the previous version is not a valid version number, THEN THE Happie_App SHALL NOT show the Whats_New_Modal.
8. IF the current App_Version is not higher than the previous version, THEN THE Happie_App SHALL NOT show the Whats_New_Modal.
9. IF there are no New_Entries, THEN THE Happie_App SHALL NOT show the Whats_New_Modal.
10. WHEN the current App_Version is higher than the previous version and there is at least one New_Entry, THE Happie_App SHALL show the Whats_New_Modal.
11. IF the Release_Notes_File cannot be loaded or parsed during the Whats_New_Check, THEN THE Happie_App SHALL NOT show the Whats_New_Modal or an error message.

### Requirement 9: Content of the What's new modal

**User Story:** As a housemate, I want the update message to focus on what is new for me, so that I do not have to read through versions I already know.

#### Acceptance Criteria

1. THE Whats_New_Modal SHALL be implemented on the existing `ModalShell` frame.
2. THE Whats_New_Modal SHALL show the title "What's new" in the active language.
3. THE Whats_New_Modal SHALL show the New_Entries in the Release_Notes_View in descending order of App_Version, each with its App_Version, release date, and notes.
4. THE Whats_New_Modal SHALL NOT show the Previous_Entries until the user activates the Previous_Versions_Button.
5. WHEN the Whats_New_Modal opens, THE Release_Notes_View SHALL show the Note_Details of every note in the New_Entries expanded.
6. WHEN the user activates the Details_Toggle of an expanded note in the Whats_New_Modal, THE Release_Notes_View SHALL collapse that note.
7. WHILE at least one Previous_Entry exists, THE Whats_New_Modal SHALL show the Previous_Versions_Button below the New_Entries.
8. WHEN the user activates the Previous_Versions_Button, THE Release_Notes_View SHALL show the Previous_Entries below the New_Entries in descending order of App_Version, with every Details_Toggle collapsed, and SHALL remove the Previous_Versions_Button.
9. WHILE no Previous_Entry exists, THE Whats_New_Modal SHALL NOT show the Previous_Versions_Button.
10. THE Whats_New_Modal SHALL show a close button in its footer.
11. WHEN the user closes the Whats_New_Modal by the close button or by any other way that `ModalShell` provides, THE Happie_App SHALL close the Whats_New_Modal.
12. WHILE the Whats_New_Modal is open, THE Whats_New_Modal SHALL scroll its body when the content is taller than the viewport and keep the footer visible.
13. THE Previous_Versions_Button SHALL be operable with the keyboard and SHALL look like a text link or secondary button, not like the close button.

### Requirement 10: Where to find the release notes

**User Story:** As a housemate, I want to know where to read the release notes again after I closed the message, so that I can look something up later.

#### Acceptance Criteria

1. THE Whats_New_Modal SHALL show the Where_To_Find_Hint in its footer above the close button, in the active language.
2. WHILE the Desktop_Layout is shown, THE Where_To_Find_Hint SHALL tell the user to open the release notes through the version number in the Sidebar.
3. WHILE the Mobile_Layout is shown, THE Where_To_Find_Hint SHALL tell the user to open the release notes through the version number in the settings.

### Requirement 11: Reuse, localization, and documentation

**User Story:** As a maintainer, I want the new modal to reuse the existing release notes view and follow the project conventions, so that the code base stays consistent.

#### Acceptance Criteria

1. THE Release_Notes_View SHALL behave as before when it is shown in the Settings_Modal: all Release_Note_Entry items in descending order, no Previous_Versions_Button, and every Details_Toggle collapsed.
2. THE Happie_App SHALL define every new UI string in both `AppStrings.resx` and `AppStrings.en.resx`.
3. THE Whats_New_Modal SHALL NOT open a second dialog on top of another dialog.
4. THE `project-context.md` component table SHALL describe the What's new view in the `SettingsModal` row and list the component that runs the Whats_New_Check.
5. THE `project-context.md` description of `ReleaseNotesView` SHALL mention the Details_Toggle and the New_Entries mode.
6. THE Whats_New_Modal and the expanded Release_Notes_View SHALL be added as new visual states to both screenshot manifests.
7. THE `project-context.md` API conventions SHALL mention that the Version_Report_Endpoint returns the previous version.
8. THE `version-tracking` requirements document SHALL get a note that its definition of Session_Start and its response of 204 for a Production_Version are replaced by this feature.
9. THE Whats_New_Modal SHALL be implemented as a view of the Settings_Modal, not as a separate dialog component. In that view THE Settings_Modal SHALL show the title "What's new", no back arrow, and no logout button.

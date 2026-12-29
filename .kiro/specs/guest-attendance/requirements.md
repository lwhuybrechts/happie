# Requirements Document

## Introduction

Happie currently tracks only housemates when coordinating dinner attendance. Households regularly have guests eating along, and they are informally announced via comment fields. This feature introduces first-class guest support: guests can be added to a day's attendance, shown in the day plan, calendar, housemates page, and statistics, and optionally log in themselves with a dedicated password to manage their own attendance, chef status, and comments.

## Glossary

- **Happie**: The progressive web app described in this document.
- **Household**: The shared living unit that authenticates with a single household password.
- **Housemate**: An authorized permanent user of a household who has full access to Happie.
- **Guest**: A person who is not a permanent housemate but can be added to day plans to eat along, and who can optionally log in with a guest password to manage their own participation.
- **Guest Profile**: The persistent record of a guest within a household: name, color, sort order, and optional password.
- **Day Plan**: The per-day overview of attendance, dinner time, dishes, comments, and history at route `/day/{date}`.
- **Attendance**: The per-person state for a given day. Housemates have a three-state toggle (eating in / not eating in / unknown); guests are always eating in while added to the day.
- **Chef**: The person responsible for (or helping with) cooking on a given day.
- **Guest Selection Modal**: The modal opened from the day plan that lists existing guests and allows adding a new guest to the day.
- **Nudge**: A push notification reminder sent from one person to another.
- **Saved Dish**: A reusable dish managed on the Saved Dishes page.
- **Statistics**: The aggregated dish and housemate statistics surfaces of Happie.
- **Guest Password**: An optional password a guest uses to log in to Happie. Must be unique across all guest passwords and household passwords.
- **Soft Delete**: Marking a profile as deleted while keeping its linked historic records, which are hidden from active surfaces and statistics.
- **Hard Delete**: Removing a profile and its data entirely, applied only when no linked records exist.
- **Allowed Surfaces**: The pages and features a guest session is explicitly granted access to; everything not granted stays inaccessible to guests.

## Requirements

### Requirement 1: Guest Management on the Day Plan

**User Story:** As a housemate, I want to add guests to a day's attendance via a small add icon, so that guests eating along are properly tracked instead of mentioned in comments.

#### Acceptance Criteria

1.1 THE Happie day plan SHALL show an add-guest icon next to the attendance section title or at the bottom of the attendance list.

1.2 WHEN a housemate opens the add-guest icon, THE Happie Guest Selection Modal SHALL open listing the existing guest profiles of the household.

1.3 WHEN a housemate selects an existing guest in the Guest Selection Modal, THE Happie day plan SHALL add that guest below the last housemate row with attendance state eating in.

1.4 WHEN a housemate creates a new guest in the Guest Selection Modal, THE Happie day plan SHALL add the new guest below the last housemate row with attendance state eating in.

1.5 WHEN a guest is added to a day plan, THE Happie attendance row for that guest SHALL NOT show the not-eating-in and unknown attendance buttons.

1.6 WHEN a housemate activates the X button on a guest's day plan row, THE Happie day plan SHALL remove that guest from the day's attendance.

1.7 THE Happie guest day plan row SHALL include a chef button so a guest can be marked as chef or cooking helper for the day.

1.8 IF a guest is removed from a day plan, THEN THE Happie day plan SHALL also delete that guest's comment for the day.

### Requirement 2: Guest Profile Management on the Housemates Page

**User Story:** As a housemate, I want guests listed in their own section on the housemates page, so I can manage their name, color, and order like housemates.

#### Acceptance Criteria

2.1 THE Happie housemates page SHALL show a separate "Guests" section below the housemates.

2.2 THE Happie "Guests" section SHALL allow renaming a guest, changing a guest's color, and reordering guests, with the same controls and constraints as housemates.

2.3 IF a guest profile is deleted and the guest has no linked attendance records or comments, THEN THE Happie "Guests" section SHALL hard delete the guest profile.

2.4 IF a guest profile is deleted and the guest has linked attendance records or comments, THEN THE Happie "Guests" section SHALL soft delete the guest profile, keeping the historic data hidden while removing the guest from active surfaces.

2.5 WHEN a guest profile is soft deleted, THE Happie day history SHALL keep showing that guest's entries with the guest's name marked as deleted.

2.6 THE Happie "Guests" section SHALL provide a per-guest link that opens the statistics view for that guest.

2.7 THE Happie "Guests" section SHALL allow adding a new guest, in addition to the add-new flow in the Guest Selection Modal.

### Requirement 3: Guest Login

**User Story:** As a guest, I want to log in to Happie with my own password, so I can manage my own participation without needing housemates to do it for me.

#### Acceptance Criteria

3.1 WHEN a guest password is set for a guest, THE Happie login flow SHALL authenticate that guest with the guest password and issue a session scoped to the guest's household.

3.2 IF a guest password is set that is already used by another guest or by a household, THEN THE Happie API SHALL reject the password with a validation error.

3.3 IF a guest password is shorter than 12 characters, THEN THE Happie API SHALL reject the password with a validation error.

3.4 IF a guest password is valid, THE Happie API SHALL accept it without requiring special characters or numbers.

3.5 IF no guest password is set, THEN THE guest SHALL NOT be able to log in to Happie.

3.6 WHEN a guest logs in, THE Happie login flow SHALL NOT offer selection of any housemate as the active user.

3.7 WHEN a guest password has been set, THE Happie API SHALL NOT provide an in-app way to update or reset that guest password.

### Requirement 4: Guest Permissions

**User Story:** As a household, I want guests to have limited access, so they can participate in days they are added to but cannot change household data.

#### Acceptance Criteria

4.1 WHEN a guest is logged in, THE Happie day plan and calendar pages SHALL show the current day and upcoming days, and past days on which the guest attended. This requirement is amended by the spec `guest-past-day-access` (Requirements 1 and 2).

4.2 WHEN a guest is logged in and added to a day, THE guest SHALL be able to remove themselves from that day.

4.3 WHEN a guest is logged in and added to a day, THE guest SHALL be able to change their own chef status for that day.

4.4 WHEN a guest is logged in and added to a day, THE guest SHALL be able to add, edit, and remove their own comment for that day.

4.5 WHEN a guest is logged in and not added to a day, THEN THE guest SHALL NOT be able to add a comment for that day.

4.6 IF a guest is removed from a day, THEN THE guest's comment for that day SHALL also be deleted.

4.7 THE guest session SHALL NOT permit changing attendance or chef status of housemates.

4.8 THE guest session SHALL NOT permit changing the dish, dinner time, or dish links of a day.

4.9 THE guest session SHALL NOT permit access to the saved dishes page or the statistics pages.

4.13 THE Happie guest access model SHALL grant page and feature access to a guest session only when explicitly opted in per page or feature.

4.14 WHEN a new page or feature is added to Happie, THE guest session SHALL NOT receive access to it unless the guest is explicitly granted access to that page or feature.

4.10 THE guest session SHALL NOT permit adding, editing, or removing housemates or other guests.

4.11 THE guest session SHALL permit changing the guest's own color but not the guest's own name.

4.12 THE guest session SHALL NOT permit changing days in the past, and SHALL NOT permit viewing past days on which the guest did not attend. This requirement is amended by the spec `guest-past-day-access` (Requirements 1, 3 and 4).

### Requirement 5: Guests in Shared Surfaces

**User Story:** As a housemate, I want guests reflected everywhere housemates appear, so the app gives a consistent picture of who is eating along.

#### Acceptance Criteria

5.1 WHEN a guest is added to a day, THE Happie eating-in count for that day SHALL include the guest.

5.2 WHEN a guest is removed from a day, THE Happie eating-in count for that day SHALL exclude the guest.

5.3 WHEN a guest is added to a day, THE Happie calendar page SHALL show the guest by their dot color for that day.

5.4 WHEN a housemate sends a nudge, THE Happie nudge recipient selection SHALL include guests added to the relevant day.

5.5 WHEN a guest is logged in, THE guest SHALL be able to nudge housemates.

5.6 WHEN a guest is logged in, THE guest SHALL be able to receive nudges.

5.7 WHEN a guest is added to or removed from a day plan, THE Happie day history SHALL record it using new guest-specific ChangeTypes.

### Requirement 6: Guests in Statistics

**User Story:** As a housemate, I want guests included in the dish and housemate statistics, so the numbers reflect everyone who actually ate along.

#### Acceptance Criteria

6.1 THE Happie housemate statistics SHALL include guests as counted participants and chefs.

6.2 THE Happie dish statistics SHALL count guest attendance and guest chef days.

6.3 IF a guest has no attendance within the selected statistics time range, THEN THE Happie statistics pages SHALL NOT show that guest in any graph or table for that time range.

6.4 WHEN a guest has at least one attendance within the selected statistics time range, THE Happie statistics pages SHALL show that guest in the graphs and tables for that time range.

6.5 WHEN a guest profile is deleted, THE statistics SHALL exclude that guest, mirroring the existing exclusion of soft-deleted housemates.

6.6 THE Happie dish statistics timeline SHALL show a guest only when that guest has been chef on a day the dish was cooked, in addition to the attendance rule of 6.4. Housemates always keep a row.

## Out of Scope

- Guest password reset or update from within the app.
- Guests managing other guests or housemates.
- Guest access to days in the past beyond read restrictions defined in Requirement 4.
- Offline queueing behavior specific to guest sessions beyond what the existing offline cache provides.

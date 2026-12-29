# Requirements Document

## Introduction

Guest sessions currently see only today and upcoming days (guest-attendance Requirements 4.1 and 4.12). A guest therefore loses sight of the days they ate along once those days have passed. This feature lets a guest session open the day plan and see the calendar entries of past days on which the guest attended. Housemates may still add a guest to a past day. A guest session may not add itself to a past day, so a guest cannot give itself access to the household's history.

Past days remain read-only for guests. Access to today and upcoming days stays as it is.

## Glossary

- **Happie**: The progressive web app described in this document.
- **API**: The Azure Functions backend of Happie.
- **Guest**: A person who is not a permanent housemate but can be added to day plans and can log in with a guest password.
- **Guest Session**: An authenticated session issued to a guest, pinned to the guest's person ID.
- **Housemate Session**: An authenticated session of a housemate.
- **Day Plan**: The per-day overview of attendance, dinner time, dishes, comments, and history at route `/day/{date}`.
- **Calendar**: The month overview at route `/calendar` and the calendar API that feeds it.
- **Today**: The current date as determined by the API's earliest-guest-date clock.
- **Past Day**: A date earlier than Today.
- **Attended Day**: A date on which the guest has an attendance record that counts as attending (eating in or unknown).
- **Guest Attendance Add**: Any operation that creates or restores an attendance record for a guest on a date, whether triggered by a housemate or by the guest.
- **Retroactive Add**: A Guest Attendance Add for a Past Day.

## Requirements

### Requirement 1: Guests see past days they attended

**User Story:** As a guest, I want to open the day plan of past days I ate along, so that I can look back at what we ate and who was there.

#### Acceptance Criteria

1.1 WHEN a Guest Session requests the Day Plan of a Past Day that is an Attended Day for that guest, THE API SHALL return the Day Plan.

1.2 IF a Guest Session requests the Day Plan of a Past Day that is not an Attended Day for that guest, THEN THE API SHALL respond with status 403 and code `FORBIDDEN`.

1.3 WHEN a Guest Session requests the Day Plan of Today or a later date, THE API SHALL return the Day Plan as it does before this feature.

1.4 WHEN a Guest Session opens the Day Plan route of an Attended Day in the past, THE Happie day plan page SHALL show that day.

1.5 IF a Guest Session opens the Day Plan route of a Past Day that is not an Attended Day, THEN THE Happie day plan page SHALL redirect the guest to the Day Plan of Today.

### Requirement 2: Guests see past days they attended in the calendar

**User Story:** As a guest, I want the calendar to show the past days I attended, so that I can find those days to open.

#### Acceptance Criteria

2.1 WHEN a Guest Session requests the Calendar for a date range, THE API SHALL include every day in the range that is Today, a later date, or a Past Day that is an Attended Day for that guest.

2.2 WHEN a Guest Session requests the Calendar for a date range, THE API SHALL omit every Past Day in the range that is not an Attended Day for that guest.

2.3 IF a Guest Session requests a Calendar range that contains no day the guest may see, THEN THE API SHALL respond with status 403 and code `FORBIDDEN`.

2.4 WHEN the Happie calendar page shows a month for a Guest Session, THE Happie calendar page SHALL show indicators for the days returned by the API and no indicator for omitted days.

2.5 WHEN a Guest Session taps a Past Day that has an indicator on the Happie calendar page, THE Happie calendar page SHALL open the Day Plan of that day.

### Requirement 3: Guests cannot add themselves retroactively

**User Story:** As a housemate, I want guests to be unable to add themselves to past days, so that a guest cannot give itself access to the household's history, while I can still record a guest who ate along on a past day.

#### Acceptance Criteria

3.1 IF a Retroactive Add is requested by a Guest Session, THEN THE API SHALL reject it with status 403 and code `FORBIDDEN`.

3.2 WHEN a Retroactive Add is requested by a Housemate Session, THE API SHALL accept it as it does before this feature.

3.3 WHEN a Guest Attendance Add targets Today or a later date, THE API SHALL accept it as it does before this feature.

3.4 WHEN a Housemate Session adds a guest to a Past Day, THE guest SHALL be able to see that day under Requirement 1 and Requirement 2.

### Requirement 4: Past days stay read-only for guests

**User Story:** As a household, I want guests to only read past days, so that history cannot be changed from a guest session.

#### Acceptance Criteria

4.1 IF a Guest Session requests a change to a Past Day, THEN THE API SHALL respond with status 403 and code `FORBIDDEN`.

4.2 WHILE a Guest Session shows a Past Day, THE Happie day plan page SHALL NOT show controls that change attendance, chef status, comments, dishes, dinner time, or nudges.

4.3 IF a Guest Session requests a nudge for a Past Day, THEN THE API SHALL respond with status 403 and code `FORBIDDEN`.

### Requirement 5: Housemate behavior is unchanged

**User Story:** As a housemate, I want to keep full access to all days, so that this change does not affect me.

#### Acceptance Criteria

5.1 WHEN a Housemate Session requests the Day Plan or Calendar for any date, THE API SHALL return it regardless of guest attendance.

5.2 WHEN a Housemate Session removes a guest from a Past Day or from any other day, THE API SHALL remove the guest's attendance as it does before this feature.

5.3 WHEN a guest is removed from a Past Day, THE API SHALL treat that day as no longer an Attended Day for that guest.

## Out of Scope

- Changing the guest-attendance password or login behavior.
- Giving guests access to statistics, saved dishes, or public dishes.
- Giving guests access to past days they did not attend.
- Showing guest-attended past days beyond the day plan and calendar surfaces.

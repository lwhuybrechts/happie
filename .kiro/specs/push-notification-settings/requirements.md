# Requirements Document

## Introduction

This feature adds a push notification settings view to the Happie settings modal. Users can turn push notifications on for the current device, choose which types of notifications they want to receive, and choose for how far ahead automatic notifications apply. A housemate or guest can have push enabled on several devices at once. When someone sends a nudge to a person who has no push-enabled device, or who has turned off that type of nudge, the sender gets feedback with the reason and a suggestion to ask the recipient to enable it.

Device registration (a browser subscription) is stored per device. Notification preferences (enabled types and date scope) are stored per person and apply to all of that person's devices.

## Glossary

- **Happie_App**: The Happie Blazor WebAssembly client.
- **Happie_API**: The Azure Functions backend that stores data and sends push notifications.
- **Settings_Modal**: The existing `SettingsModal` dialog.
- **Push_Settings_View**: The new view inside the Settings_Modal that shows push status, notification types, and date scopes.
- **This_Device_View**: The sub view of the Push_Settings_View with the push status of this Device and the enable and turn-off actions.
- **Notification_Types_View**: The sub view of the Push_Settings_View with the toggles and the Date_Scope choices.
- **Person**: A housemate or a guest of a household.
- **Device_Subscription**: A browser push subscription of one device, registered for one Person.
- **Notification_Type**: One of the following categories a Person can turn on or off: Nudge_Standard, Nudge_Custom, Attendance, Dish, Dinner_Time, Comment, Chef, Guests.
- **Nudge_Standard**: A nudge that uses a predefined message key.
- **Nudge_Custom**: A nudge that uses a custom message typed by the sender.
- **Automatic_Type**: A Notification_Type that Happie_API sends automatically when a day plan changes: Attendance, Dish, Dinner_Time, Comment, Chef, Guests.
- **Date_Scope**: A per-Automatic_Type setting with the values Today_And_Tomorrow and Today_And_Future.
- **Today_And_Tomorrow**: The Date_Scope in which only changes to the day plan of today or tomorrow trigger a notification. This is the default.
- **Today_And_Future**: The Date_Scope in which changes to the day plan of today or any later date trigger a notification.
- **Notification_Preferences**: The stored set of disabled Notification_Types and the Date_Scope per Automatic_Type for one Person.
- **Push_Status**: The state of push on the current device: Unsupported, Denied, Not_Enabled, or Enabled.
- **Push_Help_Page**: The existing `PushHelpPage` at `/push-help`.
- **Nudge_Modal**: The existing `NudgeModal`.
- **Nudge_Result**: The response of the nudge endpoint, containing delivery failures and skipped recipients.
- **Skip_Reason**: The reason a nudge was not sent to a recipient: `PUSH_NOT_ENABLED` or `TYPE_DISABLED`.
- **Combined_Dish_Notification**: An automatic notification caused by one save that changes both the dish and the dinner time.

## Requirements

### Requirement 1: Entry point in the settings modal

**User Story:** As a user, I want to open the push notification settings from the settings modal, so that I can find them where other app settings live.

#### Acceptance Criteria

1. THE Settings_Modal SHALL show a link to the Push_Settings_View.
2. WHEN the user activates the link, THE Settings_Modal SHALL display the Push_Settings_View with a back control and without the logout button.
3. WHEN the user activates the back control in the Push_Settings_View, THE Settings_Modal SHALL display its main view.
4. WHILE the session belongs to a guest, THE Settings_Modal SHALL show the link to the Push_Settings_View.

### Requirement 2: Push status and enabling push on this device

**User Story:** As a user, I want to see whether push works on this device and turn it on from the settings view, so that I do not have to search for the right place.

#### Acceptance Criteria

1. WHEN the Push_Settings_View opens, THE Happie_App SHALL determine the Push_Status from the browser support, the browser permission, and the existing Device_Subscription of this device.
2. WHILE the Push_Status is Not_Enabled, THE Push_Settings_View SHALL show a button to enable push notifications on this device.
3. WHEN the user activates the enable button and grants the browser permission, THE Happie_App SHALL register a Device_Subscription for the current Person.
4. WHEN the Device_Subscription is registered, THE Push_Settings_View SHALL show the Push_Status Enabled.
5. WHILE the Push_Status is Unsupported, THE Push_Settings_View SHALL show an explanation and a link to the Push_Help_Page.
6. WHILE the Push_Status is Denied, THE Push_Settings_View SHALL show an explanation that the user must change the permission in the browser settings and a link to the Push_Help_Page.
7. IF the user declines the browser permission request, THEN THE Push_Settings_View SHALL show the Push_Status Denied.
8. IF registering the Device_Subscription fails, THEN THE Push_Settings_View SHALL show an error message and keep the Push_Status Not_Enabled.
9. WHILE the Push_Status is Enabled, THE Push_Settings_View SHALL show an action to turn off push notifications on this device.
10. WHEN the user turns off push on this device, THE Happie_App SHALL remove the Device_Subscription of this device and THE Happie_API SHALL delete only that Device_Subscription.
11. WHILE the Happie_App is offline, THE Push_Settings_View SHALL disable the enable and turn-off actions.

### Requirement 3: Notification types and preferences

**User Story:** As a user, I want to choose which types of push notifications I receive, so that I only get messages I care about.

#### Acceptance Criteria

1. THE Push_Settings_View SHALL list every Notification_Type with a name, a short description, and a toggle.
2. THE Happie_API SHALL treat every Notification_Type as enabled for a Person who has no stored Notification_Preferences.
3. WHEN the Push_Settings_View opens, THE Happie_App SHALL load the Notification_Preferences of the current Person from the Happie_API.
4. WHEN the user changes a toggle, THE Happie_App SHALL save the Notification_Preferences of the current Person through the Happie_API.
5. IF saving the Notification_Preferences fails, THEN THE Push_Settings_View SHALL revert the toggle and show an error message.
6. THE Happie_API SHALL store the Notification_Preferences per Person and apply them to every Device_Subscription of that Person.
7. WHEN a new Notification_Type is added in a later version, THE Happie_API SHALL treat that Notification_Type as enabled for every Person.
8. WHILE the Push_Status is not Enabled, THE Notification_Types_View SHALL keep the toggles and Date_Scope choices enabled and SHALL show a warning that points to the This_Device_View, because the Notification_Preferences belong to the Person and not to the Device.
9. WHILE the Happie_App is offline or a save is running, THE Notification_Types_View SHALL show the toggles and the Date_Scope choices as disabled.
12. THE warning of the Notification_Types_View SHALL show the words "This device" as a link-styled button that opens the This_Device_View, and SHALL NOT state that notifications are not received.
10. THE Happie_API SHALL allow guests to read and change their own Notification_Preferences.
11. THE Happie_API SHALL reject a request that reads or changes the Notification_Preferences of another Person.

### Requirement 4: Date scope for automatic notifications

**User Story:** As a user, I want to choose per notification type whether I am notified about today and tomorrow only, or about every future date, so that I can follow plans further ahead when I want to.

#### Acceptance Criteria

1. THE Push_Settings_View SHALL show a Date_Scope choice for each Automatic_Type.
2. THE Happie_API SHALL use Today_And_Tomorrow as the Date_Scope of an Automatic_Type for a Person who has no stored value for it.
3. WHEN the user changes a Date_Scope, THE Happie_App SHALL save it with the Notification_Preferences of the current Person.
4. THE Push_Settings_View SHALL NOT show a Date_Scope choice for Nudge_Standard and Nudge_Custom.
5. WHILE an Automatic_Type is turned off, THE Notification_Types_View SHALL hide its Date_Scope choice.
7. THE Notification_Types_View SHALL show the Date_Scope choice as a two-option segmented control (radio group) centered under the description, without a visible label but with an accessible name ("For which days: {type name}"). The options read "Today and tomorrow" and "Today and future days".
6. THE Happie_API SHALL NOT send an automatic notification for a day plan of a date before today.

### Requirement 5: Multiple devices per person

**User Story:** As a user, I want push on my phone and on my tablet at the same time, so that I do not lose notifications when I use another device.

#### Acceptance Criteria

1. THE Happie_API SHALL store one Device_Subscription for each distinct push endpoint of a Person.
2. WHEN a device registers a Device_Subscription for a Person, THE Happie_API SHALL keep the existing Device_Subscriptions of that Person on other endpoints.
3. WHEN a device registers a Device_Subscription for a Person and the same endpoint is registered for another Person in the household, THE Happie_API SHALL delete the Device_Subscription of the other Person.
4. WHEN a device registers a Device_Subscription for a Person on an endpoint that is already registered for that Person, THE Happie_API SHALL update the existing Device_Subscription and not create a second one.
5. WHEN a Person is deleted, THE Happie_API SHALL delete all Device_Subscriptions of that Person.
6. WHEN the user logs out, switches household, or the stored session token expires, THE Happie_App SHALL unsubscribe this device and THE Happie_API SHALL delete only the Device_Subscription whose endpoint matches.
7. WHEN the browser issues a new subscription for this device, THE Happie_App SHALL register it for the current Person.
8. THE Happie_API SHALL deliver each push notification to every Device_Subscription of every recipient Person.
9. IF delivery to one Device_Subscription fails, THEN THE Happie_API SHALL continue delivery to the other Device_Subscriptions of the same Person.
10. IF the push service reports that a Device_Subscription no longer exists, THEN THE Happie_API SHALL delete that Device_Subscription.

### Requirement 6: Migration of existing subscriptions

**User Story:** As an existing user, I want my push notifications to keep working after the update, so that I do not have to enable push again.

#### Acceptance Criteria

1. THE Happie_API SHALL treat a Device_Subscription stored in the previous format as a valid Device_Subscription of its Person.
2. WHEN a device re-registers a Device_Subscription whose endpoint matches a record in the previous format, THE Happie_API SHALL replace that record with a record in the new format.
3. WHEN the Happie_App starts with a signed-in Person and an existing Device_Subscription on this device, THE Happie_App SHALL re-register that Device_Subscription with the Happie_API.

### Requirement 7: Preferences applied to automatic notifications

**User Story:** As a user, I want automatic notifications to follow my settings, so that I am not notified about things I turned off.

#### Acceptance Criteria

1. THE Happie_API SHALL map every change that triggers an automatic notification to exactly one Automatic_Type, except for a Combined_Dish_Notification.
2. IF a change has no mapped Automatic_Type, THEN THE Happie_API SHALL throw an `InvalidOperationException`.
3. WHEN a day plan change triggers an automatic notification, THE Happie_API SHALL send it only to recipients who have the mapped Automatic_Type turned on.
4. WHEN a day plan change triggers an automatic notification, THE Happie_API SHALL send it only to recipients for whom the date of the change falls within the Date_Scope of the mapped Automatic_Type.
5. WHEN a save triggers a Combined_Dish_Notification, THE Happie_API SHALL send it to a recipient when at least one of Dish and Dinner_Time is turned on for that recipient and the date falls within the Date_Scope of that Automatic_Type.
6. THE Happie_API SHALL continue to exclude the Person who made the change from the recipients of an automatic notification.
7. IF delivery of an automatic notification fails, THEN THE Happie_API SHALL log the failure and complete the save operation.
8. THE Happie_API SHALL continue to send a dinner time notification only when the existing dinner time notification rule is satisfied.

### Requirement 8: Preferences applied to nudges

**User Story:** As a user, I want nudges to respect the recipient's settings, so that a recipient who turned a nudge type off is not notified.

#### Acceptance Criteria

1. WHEN a nudge uses a predefined message key, THE Happie_API SHALL classify it as Nudge_Standard.
2. WHEN a nudge uses a custom message, THE Happie_API SHALL classify it as Nudge_Custom.
3. IF a recipient has no Device_Subscription, THEN THE Happie_API SHALL NOT send the nudge to that recipient and SHALL add the recipient to the Nudge_Result with the Skip_Reason `PUSH_NOT_ENABLED`.
4. IF a recipient has the Notification_Type of the nudge turned off, THEN THE Happie_API SHALL NOT send the nudge to that recipient and SHALL add the recipient to the Nudge_Result with the Skip_Reason `TYPE_DISABLED`.
5. IF a recipient has no Device_Subscription and has the Notification_Type of the nudge turned off, THEN THE Happie_API SHALL add the recipient to the Nudge_Result with the Skip_Reason `PUSH_NOT_ENABLED`.
6. WHEN a recipient has at least one Device_Subscription and the Notification_Type of the nudge turned on, THE Happie_API SHALL send the nudge to every Device_Subscription of that recipient.
7. THE Happie_API SHALL NOT report a recipient as a delivery failure when delivery succeeds on at least one Device_Subscription of that recipient.
8. THE Happie_API SHALL keep delivery failures and skipped recipients in separate lists of the Nudge_Result.
9. THE Happie_API SHALL define the Skip_Reason values as constants.

### Requirement 9: Nudge feedback for the sender

**User Story:** As a user who sends a nudge, I want to know when it could not be delivered and why, so that I can ask the recipient to turn nudges on.

#### Acceptance Criteria

1. WHEN the Nudge_Result contains skipped recipients, THE Nudge_Modal SHALL show the name of each skipped recipient with the message for its Skip_Reason.
2. WHEN the Skip_Reason is `PUSH_NOT_ENABLED`, THE Nudge_Modal SHALL tell the sender that the recipient has not enabled push notifications.
3. WHEN the Skip_Reason is `TYPE_DISABLED`, THE Nudge_Modal SHALL tell the sender that the recipient has turned off this type of nudge.
4. WHEN the Nudge_Result contains skipped recipients, THE Nudge_Modal SHALL suggest that the sender asks those recipients to enable nudge notifications in their notification settings.
5. WHEN the Nudge_Result contains skipped recipients and recipients that received the nudge, THE Nudge_Modal SHALL show which recipients received it and which did not.
6. WHEN every recipient of a nudge is skipped, THE Nudge_Modal SHALL NOT report the nudge as sent.
7. THE Happie_App SHALL show all texts of the Push_Settings_View and all Skip_Reason messages in the active language, Dutch or English.
8. WHEN the user activates the Push_Help_Page link in the Push_Settings_View, THE Happie_App SHALL navigate to `/push-help`.

### Requirement 10: Guest access

**User Story:** As a guest, I want to manage my own push notifications, so that I can follow the dinner plan like housemates do.

#### Acceptance Criteria

1. WHILE the session belongs to a guest, THE Push_Settings_View SHALL be available.
2. WHILE the session belongs to a guest, THE Happie_API SHALL allow the endpoints for reading and changing Notification_Preferences.
3. WHILE the session belongs to a guest, THE Happie_API SHALL allow the registration and removal of Device_Subscriptions.
4. THE Happie_API SHALL apply the same Notification_Preferences rules to guests and housemates.
5. WHEN a guest is deleted, THE Happie_API SHALL delete the Notification_Preferences of that guest.
6. WHEN a housemate is deleted, THE Happie_API SHALL delete the Notification_Preferences of that housemate.

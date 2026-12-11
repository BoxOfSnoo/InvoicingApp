# save-button-style Specification

## Purpose

Defines the consistent look and placement of save and primary/commit action buttons across the app's settings pages and dialogs, so every screen commits changes with the same icon, color, and bottom-anchored button as the invoice and customer screens.

## Requirements

### Requirement: Consistent save button appearance
Save and primary/commit action buttons SHALL render the save icon used by the invoice and customer save buttons immediately to the left of their text label in a single horizontal row. The icon SHALL be drawn in blue (#1976D2) while the button is enabled and SHALL dim to gray while the button is disabled. The label text SHALL remain visible next to the icon.

#### Scenario: Enabled button shows blue icon and label
- **WHEN** a save or primary action button is enabled and rendered
- **THEN** it shows the save icon in blue (#1976D2) followed by its text label in one horizontal row

#### Scenario: Disabled button icon dims
- **WHEN** a save or primary action button that can be disabled is in the disabled state
- **THEN** its icon is drawn in gray instead of blue, while the label remains visible

### Requirement: Settings pages anchor save actions in a bottom toolbar
Each settings tab that persists changes (Business Profile, Taxes, Connections, Theme) SHALL place its save action in a bottom-docked action toolbar below the tab's fields, with any status message shown above that toolbar. No plain inline save button SHALL remain among the tab's fields.

#### Scenario: Settings tab save action is bottom-anchored
- **WHEN** the user opens any settings tab that persists changes
- **THEN** its save action appears in a bottom toolbar below the tab's fields, styled with the consistent appearance

#### Scenario: No inline save button remains
- **WHEN** a settings tab that persists changes is displayed
- **THEN** no plain inline save button remains among the tab's fields

### Requirement: Dialog primary actions use the consistent appearance
The primary/commit action button of each dialog SHALL use the consistent save button appearance: the Save button of the unsaved-changes confirmation dialog, the Import button of the spreadsheet import dialog, the Paste button of the paste column-mapping dialog, and the Add Selected button of the solidtime picker dialog. Secondary buttons (Cancel, Discard, Reload, Yes, No) SHALL NOT be required to use this appearance.

#### Scenario: Dialog primary button uses consistent appearance
- **WHEN** the confirmation, spreadsheet import, paste column-mapping, or solidtime picker dialog is shown
- **THEN** its primary/commit button renders with the consistent icon and color appearance

#### Scenario: Dialog secondary buttons are unchanged
- **WHEN** any of these dialogs is shown
- **THEN** its secondary buttons (Cancel, Discard, Reload, Yes, No) keep their existing plain appearance
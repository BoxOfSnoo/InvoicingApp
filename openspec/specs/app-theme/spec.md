# app-theme Specification

## Purpose

Defines the application-wide UI theme: the user-facing Light/Dark/System choice, where it is stored, and when the chosen theme is applied to the running app.

## Requirements

### Requirement: Application theme selector
The Theme tab of Settings SHALL offer an application theme choice of Light, Dark, or System, defaulting to System. System SHALL follow the operating system theme setting.

#### Scenario: Choosing a theme
- **WHEN** the user selects Light, Dark, or System in the Theme tab
- **THEN** the application UI switches to that theme immediately

#### Scenario: System follows the OS
- **WHEN** the theme is System and the operating system theme changes
- **THEN** the application UI follows the operating system theme

### Requirement: Theme persists per database
The application theme choice SHALL be stored in the settings of the active database and reloaded when a database is opened or switched. A missing or unrecognized stored value SHALL fall back to System.

#### Scenario: Choice survives restart
- **WHEN** the user picks a theme, closes the app, and reopens it with the same database
- **THEN** the chosen theme is applied at startup before the main window appears

#### Scenario: Database switch
- **WHEN** the user switches to a different database that stores a different theme
- **THEN** the application UI adopts the theme stored in that database

#### Scenario: Invalid stored value
- **WHEN** the settings row contains a theme value other than Light, Dark, or System
- **THEN** the application uses System

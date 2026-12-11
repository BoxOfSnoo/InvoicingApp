# Spec Delta

## Purpose

Gives users a standard About entry at the bottom of the sidebar showing the app name, version number, and a clickable link to the project's GitHub repository.

## ADDED Requirements

### Requirement: About navigation entry
The sidebar SHALL show an "About" entry as the last navigation item, with an info-circle icon.

#### Scenario: About appears last in sidebar
- **WHEN** the main window opens
- **THEN** the sidebar lists Invoices, Reports, Customers, Settings, then About last, each with its icon

#### Scenario: Opening the About page
- **WHEN** the user clicks the About entry
- **THEN** the About page is displayed

### Requirement: About page content
The About page SHALL display the app name "InvoicingApp", the application version number, and a clickable link to https://github.com/BoxOfSnoo/InvoicingApp.

#### Scenario: Version is shown
- **WHEN** the About page is displayed
- **THEN** it shows the version number 0.5.0 (the assembly informational version)

#### Scenario: Repository link opens in browser
- **WHEN** the user clicks the repository link
- **THEN** the system default browser opens https://github.com/BoxOfSnoo/InvoicingApp

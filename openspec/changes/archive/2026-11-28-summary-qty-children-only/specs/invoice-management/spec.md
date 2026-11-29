# Spec Delta

## ADDED Requirements

### Requirement: Summary lines total from their children
The system SHALL compute a summary line's total as the sum of its children's quantities times the summary's unit price. A summary line's own quantity SHALL NOT contribute to its total while it has children. When a line gains its first child by demotion and that child has no quantity, the parent's quantity SHALL be copied onto the child and the parent's quantity SHALL become zero.

#### Scenario: Child quantity replaces the parent's
- **GIVEN** a draft line with quantity 5 and unit price 100.00
- **WHEN** an empty line is added and demoted under it, and the child's quantity is set to 2
- **THEN** the child shows quantity 2, the parent's quantity is zero, and the group total is 200.00

#### Scenario: Transfer on demote keeps the visible amount
- **GIVEN** a draft line with quantity 5 and unit price 100.00
- **WHEN** an empty line is demoted under it
- **THEN** the child receives quantity 5, the parent's quantity becomes zero, and the group total is unchanged at 500.00

#### Scenario: Demoting a line that already has quantity
- **GIVEN** line A with quantity 5 and unit price 100.00, followed by line B with quantity 2
- **WHEN** line B is demoted under line A
- **THEN** line B keeps quantity 2 and the group total is 200.00; line A's quantity does not contribute

#### Scenario: Exported summary matches on-screen summary
- **WHEN** an invoice with a summary line and children is exported
- **THEN** the exported summary quantity and total equal the on-screen rolled-up values

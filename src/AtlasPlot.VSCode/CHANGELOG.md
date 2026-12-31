# Changelog of AtlasPlot Designer for VS Code

The extension runs the AtlasPlot Designer it carries: each version has the designer of the AtlasPlot of its day.

## 0.2.1

- Release version metadata for the designer.

## 0.2.0

The icon of AtlasPlot, and the designer with the controls that came to AtlasPlot since 0.1.10, checked inside VS Code:

- Lists, trees, grids and choices filled from an `ItemsSource`, with what each row shows (`DisplayMemberBinding`).
- Columns of a type in a `DataGrid`, `ListBox` or `TreeView` (text, check box, list, number, date), edited in the editor
  of columns with their type.
- Errors of a value: a `TextBox`'s `Pattern` with its ready patterns and a field to test a text against it,
  `PatternMessage`, `IsRequired`.
- `HyperlinkButton` and its address; `ComboBox` with several choices (`SelectionMode` Multiple, `ShowsSelectAll`).
- Commands: the view's list of `FigureCommand`s (in the outline), and the row Command of a button, a menu item or a
  ribbon button.
- Formatted text: the `Inlines` of a `TextBlock` in the editor of pieces (bold, italic, underlined, a color, a link), from
  the inspector or the palette's **Edit formatted text…**.
- What the designer's tab **Problems** lists is in VS Code's **Problems** too, on the line where each control is made.
- The palette (**AtlasPlot: Designer Commands**) has **Find a property**: a name typed shows its rows in the inspector,
  Enter edits the first.

## 0.1.10

- The button Events shows the events in the inspector's table.

## 0.1.9

- The designer's colors follow VS Code's theme (`atlasplot.designerTheme`).

## 0.1.8

- The keyboard goes back to the designer's tab after a dialog or the window of F5 closes.

## 0.1.7

- Keys and windows checked with a real keyboard and mouse.

## 0.1.3 to 0.1.6

- A tab opened from a backup starts with its changes not saved; fixes of the designer (the outline, the clipboard, a new
  build with another zoom).

## 0.1.0 to 0.1.2

- AtlasPlot Designer in a tab of VS Code: undo, redo, save, revert and hot exit are VS Code's; a double click opens a
  handler in the code beside.

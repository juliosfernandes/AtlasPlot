# AtlasPlot Designer for VS Code

Edit the views of [AtlasPlot](https://github.com/juliosfernandes/AtlasPlot) — their `.Designer.cs` files — with the
AtlasPlot Designer, inside VS Code.

- Right-click a view's `.Designer.cs` or `.cs` file in the Explorer, or the tab of an open one, and choose
  **Open in AtlasPlot Designer**. A `.Designer.cs` file of Windows Forms keeps opening as text.
- The designer runs as `AtlasPlot.Designer.exe` beside VS Code, one for each tab; its frames are shown in the tab.
- Undo, redo, save, revert and hot exit are VS Code's. Double-clicking a control opens its handler in the code beside.
- **AtlasPlot: Designer Commands** opens the designer's palette of commands (also **Find a property** and the tasks of
  the control selected, such as **Edit columns…** and **Edit formatted text…**).
- What the designer's tab Problems lists is in VS Code's Problems too, on the line where each control is made.
- `atlasplot.designerPath` runs another `AtlasPlot.Designer.exe` than the one in the extension.

The designer runs code of the project (its build and its controls) to draw the view, so the extension is disabled in
workspaces that are not trusted. Windows only.

namespace AtlasPlot.Cookbook.Pages
{
    // The pages whose recipes are in the classes of other pages: a recipe says its page with [Recipe(..., Page = "lists")].

    [CookbookCategory(21, "2d-axes", "2D axes", "Dates, logarithmic scales and two Y axes: what the axes of a 2D plot can show.", Section = "2D plots")]
    public static class Axes2DPage { }

    [CookbookCategory(51, "panels", "Panels and docking", "Panels that place what is in them (grid, dock, stack, canvas, tables), splitters that resize them, and elements anchored or docked in the figure.", Section = "Layout and containers")]
    public static class PanelsPage { }

    [CookbookCategory(61, "lists", "Lists, trees and grids", "ListBox, TreeView and DataGrid draw only the rows in view, so they hold many thousands. They share columns that resize, sort, move and hide, check boxes, icons and the selection.", Section = "Controls")]
    public static class ListsPage { }

    [CookbookCategory(62, "menus", "Menus, bars and panels", "Context menus, menu bars, drop-downs, toolbars, title and status bars, and panels of settings that open on hover.", Section = "Controls")]
    public static class MenusPage { }

    [CookbookCategory(63, "plot-controls", "Controls for a plot", "Controls that belong to an axes (a view cube, a navigation pad, an overview, a legend, a color range, a toolbar), and plottables that react to the pointer themselves: IClickable (pressed, released, clicked) and IHoverable (the mouse comes and goes).", Section = "Controls")]
    public static class PlotControlsPage { }

    [CookbookCategory(65, "own-controls", "Themes and controls of your own", "A dark theme for every control, names for a screen reader, a control that draws itself, and the attributes the designer reads.", Section = "Controls")]
    public static class OwnControlsPage { }
}

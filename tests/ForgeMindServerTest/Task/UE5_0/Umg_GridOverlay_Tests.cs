// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using static ForgeMindServer.Test.BlueprintTestHelper;

namespace ForgeMindServer.Test.Task.UE5_0;

using Task = System.Threading.Tasks.Task;

// =========================================================================
// No. 145 - UMG Grid And Overlay Containers (UE 5.0)
//           - from the UE 5.0 UMG task doc "UMG - grid and overlay containers"
//             (Tasks/UE_5.0UMG/UMG-GridAndOverlayContainers.md)
//
// Verification chain (spec section 6, done before writing):
//   * Engine source (UE 5.0.3): GridSlot.h - Padding, HorizontalAlignment,
//     VerticalAlignment, Row, RowSpan, Column, ColumnSpan, Layer, Nudge (FVector2D);
//     GridPanel.h - TArray<float> ColumnFill / RowFill; UniformGridSlot.h -
//     HorizontalAlignment, VerticalAlignment, Row, Column (no padding member);
//     UniformGridPanel.h - FMargin SlotPadding, MinDesiredSlotWidth,
//     MinDesiredSlotHeight; OverlaySlot.h - only Padding / HorizontalAlignment /
//     VerticalAlignment (no zOrder: stacking order is child order, the doc itself
//     retracted the IR-table zOrder on OverlaySlot).
//   * Bridge surface: set_widget_slot_property admits exactly row / column / rowSpan /
//     columnSpan / layer / nudge on a grid slot and row / column on a uniform-grid slot
//     (GridSlotKeys / UniformGridSlotKeys, ForgeMindBridgeClient_WidgetChildren.cpp:1096,
//     :1122 - the uniform-grid set deliberately omits padding, so a padding write is
//     refused by name); overlay slots use the plain key set (padding + alignments).
//   * DSL surface: ParseSlotArgs accepts the named arguments row, column, rowSpan,
//     columnSpan, layer and nudge (WidgetBlueprintTranslator.cs:1415-1587); container
//     panels accept bare children and container-level array initializers
//     (WidgetAwareValue, WidgetBlueprintTranslator.cs:1927-1967); positional
//     HAlign_/VAlign_ tokens on Slot(...) are the No. 129 form.
//
// Rulings applied (user, 2026-11-24):
//   * The doc's "Slot(Row(0), Column(0))" chained builder is not the grammar's form -
//     the slot DSL carries named arguments, so the B side writes Slot(row: 0, column: 0)
//     and the doc is synced to that (document B/DSL form matches the test).
//   * The UniformGrid padding negative lives on the step channel only (ApplyDsl fails
//     on any bridge refusal); the B side keeps the legal surface.
//   * Mis-touch comparison (VerifyIrSnapshot) was inserted here on the user's
//     instruction (spec section 9); it covers all five questions on both channels.
// =========================================================================

public sealed class Umg_GridOverlay : ITestCase
{
    public string Name => "UMG Grid And Overlay Containers (UE 5.0)";
    public string? Group => "UE5.0";
    public int Order => 145;

    public async Task Run(TestContext ctx)
    {
        BuildQ1_GridPanelRowColumn(ctx);
        BuildQ2_GridSlotSpanLayerNudge(ctx);
        BuildQ3_GridPanelColumnFillRowFill(ctx);
        BuildQ4_UniformGridAndSlotPadding(ctx);
        BuildQ5_OverlayBareChildrenAndOrder(ctx);

        await Task.CompletedTask;
    }

    // Q1: three cells placed by row / column.
    private static void BuildQ1_GridPanelRowColumn(TestContext ctx)
    {
        const string a1 = "/Game/Tests/UE5_0/Umg_Grid1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a1, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Grid1_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a1, @class = "GridPanel", name = "Root",
        }), "added", "add_widget_child GridPanel Root");
        foreach ((string name, int row, int column, string text) in new[]
        {
            ("Cell00", 0, 0, "0,0"),
            ("Cell01", 0, 1, "0,1"),
            ("Cell10", 1, 0, "1,0"),
        })
        {
            StepOk(ctx, EditorCall(ctx, "add_widget_child", new
            {
                path = a1, @class = "TextBlock", name, parent = "Root",
            }), "added", $"add_widget_child TextBlock {name}");
            SetWidgetText(ctx, a1, name, "UmgGrid1", text);
            StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
            {
                path = a1, widget = name, property = "row", value = row,
            }), "set", $"set_widget_slot_property {name} row={row}");
            StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
            {
                path = a1, widget = name, property = "column", value = column,
            }), "set", $"set_widget_slot_property {name} column={column}");
        }

        CompileAndSave(ctx, a1);
        VerifyIrSnapshot(ctx, a1);

        const string b1 = "/Game/Tests/UE5_0/Umg_Grid1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b1 }),
            "saved", "save_asset Umg_Grid1_B");
        VerifyIrSnapshot(ctx, b1);
        VerifyIrSnapshot(ctx, a1, b1);
        ExpectSameWidgetIr(ctx, a1, b1, "Cell00", slot: true);
        ExpectSameWidgetIr(ctx, a1, b1, "Cell10", slot: true);
    }

    // Q2: spans, layer and nudge on grid slots.
    private static void BuildQ2_GridSlotSpanLayerNudge(TestContext ctx)
    {
        const string a2 = "/Game/Tests/UE5_0/Umg_Grid2_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a2, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Grid2_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "GridPanel", name = "Root",
        }), "added", "add_widget_child GridPanel Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "Border", name = "WideHeader", parent = "Root",
        }), "added", "add_widget_child Border WideHeader");
        foreach ((string property, object value) in new (string, object)[]
        {
            ("row", 0),
            ("column", 0),
            ("columnSpan", 2),
            ("rowSpan", 1),
            ("layer", 2),
        })
        {
            StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
            {
                path = a2, widget = "WideHeader", property, value,
            }), "set", $"set_widget_slot_property WideHeader {property}={value}");
        }
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a2, @class = "TextBlock", name = "Body", parent = "Root",
        }), "added", "add_widget_child TextBlock Body");
        SetWidgetText(ctx, a2, "Body", "UmgGrid2", "Spanning body row");
        foreach ((string property, object value) in new (string, object)[]
        {
            ("row", 1),
            ("column", 0),
            ("columnSpan", 2),
            ("nudge", new { x = 4.0, y = -2.0 }),
        })
        {
            StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
            {
                path = a2, widget = "Body", property, value,
            }), "set", $"set_widget_slot_property Body {property}");
        }

        CompileAndSave(ctx, a2);
        VerifyIrSnapshot(ctx, a2);

        const string b2 = "/Game/Tests/UE5_0/Umg_Grid2_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b2 }),
            "saved", "save_asset Umg_Grid2_B");
        VerifyIrSnapshot(ctx, b2);
        VerifyIrSnapshot(ctx, a2, b2);
        ExpectSameWidgetIr(ctx, a2, b2, "WideHeader", slot: true);
        ExpectSameWidgetIr(ctx, a2, b2, "Body", slot: true);
        ExpectSameWidgetIr(ctx, a2, b2, "Body");
    }

    // Q3: container-level ColumnFill / RowFill - TArray<float> arrays.
    private static void BuildQ3_GridPanelColumnFillRowFill(TestContext ctx)
    {
        const string a3 = "/Game/Tests/UE5_0/Umg_Grid3_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a3, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Grid3_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "GridPanel", name = "Root",
        }), "added", "add_widget_child GridPanel Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "TextBlock", name = "C0", parent = "Root",
        }), "added", "add_widget_child TextBlock C0");
        SetWidgetText(ctx, a3, "C0", "UmgGrid3", "narrow");
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a3, widget = "C0", property = "row", value = 0,
        }), "set", "set_widget_slot_property C0 row=0");
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a3, widget = "C0", property = "column", value = 0,
        }), "set", "set_widget_slot_property C0 column=0");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a3, @class = "TextBlock", name = "C1", parent = "Root",
        }), "added", "add_widget_child TextBlock C1");
        SetWidgetText(ctx, a3, "C1", "UmgGrid3", "wide");
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a3, widget = "C1", property = "row", value = 0,
        }), "set", "set_widget_slot_property C1 row=0");
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a3, widget = "C1", property = "column", value = 1,
        }), "set", "set_widget_slot_property C1 column=1");
        // container-level arrays land on the panel itself, next to its Name
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a3, component = "Root", property = "ColumnFill",
            value = new[] { 1.0, 2.0 },
        }), "set", "set_component_property Root ColumnFill=[1,2]");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a3, component = "Root", property = "RowFill",
            value = new[] { 1.0 },
        }), "set", "set_component_property Root RowFill=[1]");

        CompileAndSave(ctx, a3);
        VerifyIrSnapshot(ctx, a3);

        const string b3 = "/Game/Tests/UE5_0/Umg_Grid3_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b3 }),
            "saved", "save_asset Umg_Grid3_B");
        VerifyIrSnapshot(ctx, b3);
        VerifyIrSnapshot(ctx, a3, b3);
        ExpectSameWidgetIr(ctx, a3, b3, "C1", slot: true);
    }

    // Q4: UniformGridPanel - container-level SlotPadding, the uniform slot's
    // row/column only (padding on a uniform slot is refused by name).
    private static void BuildQ4_UniformGridAndSlotPadding(TestContext ctx)
    {
        const string a4 = "/Game/Tests/UE5_0/Umg_UGrid1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a4, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_UGrid1_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a4, @class = "UniformGridPanel", name = "Root",
        }), "added", "add_widget_child UniformGridPanel Root");
        foreach ((string name, int row, int column, string text) in new[]
        {
            ("K1", 0, 0, "1"),
            ("K2", 0, 1, "2"),
            ("K3", 1, 0, "3"),
        })
        {
            StepOk(ctx, EditorCall(ctx, "add_widget_child", new
            {
                path = a4, @class = "Button", name, parent = "Root",
            }), "added", $"add_widget_child Button {name}");
            StepOk(ctx, EditorCall(ctx, "add_widget_child", new
            {
                path = a4, @class = "TextBlock", name = $"{name}Text", parent = name,
            }), "added", $"add_widget_child TextBlock {name}Text under {name}");
            SetWidgetText(ctx, a4, $"{name}Text", "UmgUGrid1", text);
            StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
            {
                path = a4, widget = name, property = "row", value = row,
            }), "set", $"set_widget_slot_property {name} row={row}");
            StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
            {
                path = a4, widget = name, property = "column", value = column,
            }), "set", $"set_widget_slot_property {name} column={column}");
        }
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a4, component = "Root", property = "SlotPadding",
            value = new { left = 4.0, top = 4.0, right = 4.0, bottom = 4.0 },
        }), "set", "set_component_property Root SlotPadding=(4,4,4,4)");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a4, component = "Root", property = "MinDesiredSlotWidth", value = 64.0,
        }), "set", "set_component_property Root MinDesiredSlotWidth=64");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a4, component = "Root", property = "MinDesiredSlotHeight", value = 64.0,
        }), "set", "set_component_property Root MinDesiredSlotHeight=64");

        // UUniformGridSlot declares no padding, so the key is refused, not applied
        var badPadding = EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a4, widget = "K1", property = "padding",
            value = new { left = 4.0, top = 4.0, right = 4.0, bottom = 4.0 },
        });
        ctx.AssertTrue(!GetBool(badPadding, "set"),
            $"padding accepted on a UUniformGridSlot for {a4} (UniformGridSlotKeys deliberately " +
            $"omits it): {badPadding.ToJsonString()}");

        CompileAndSave(ctx, a4);
        VerifyIrSnapshot(ctx, a4);

        const string b4 = "/Game/Tests/UE5_0/Umg_UGrid1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b4 }),
            "saved", "save_asset Umg_UGrid1_B");
        VerifyIrSnapshot(ctx, b4);
        VerifyIrSnapshot(ctx, a4, b4);
        ExpectSameWidgetIr(ctx, a4, b4, "K1Text");
    }

    // Q5: Overlay stacking - child order is the stacking order, plain slots carry
    // the two alignments, bare children and Slot(...).With(...) may interleave.
    private static void BuildQ5_OverlayBareChildrenAndOrder(TestContext ctx)
    {
        const string a5 = "/Game/Tests/UE5_0/Umg_Overlay1_A";

        StepOk(ctx, EditorCall(ctx, "create_blueprint", new
        {
            path = a5, parentClass = "UserWidget",
        }), "created", "create_blueprint Umg_Overlay1_A");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a5, @class = "Overlay", name = "Root",
        }), "added", "add_widget_child Overlay Root");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a5, @class = "Image", name = "Frame", parent = "Root",
        }), "added", "add_widget_child Image Frame (bottom of the stack)");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a5, @class = "ProgressBar", name = "Fill", parent = "Root",
        }), "added", "add_widget_child ProgressBar Fill");
        StepOk(ctx, EditorCall(ctx, "set_component_property", new
        {
            path = a5, component = "Fill", property = "Percent", value = 0.6,
        }), "set", "set_component_property Fill Percent=0.6");
        StepOk(ctx, EditorCall(ctx, "add_widget_child", new
        {
            path = a5, @class = "TextBlock", name = "Caption", parent = "Root",
        }), "added", "add_widget_child TextBlock Caption (top of the stack)");
        SetWidgetText(ctx, a5, "Caption", "UmgOverlay1", "Loading");
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a5, widget = "Caption", property = "hAlign", value = "HAlign_Center",
        }), "set", "set_widget_slot_property Caption hAlign=HAlign_Center");
        StepOk(ctx, EditorCall(ctx, "set_widget_slot_property", new
        {
            path = a5, widget = "Caption", property = "vAlign", value = "VAlign_Bottom",
        }), "set", "set_widget_slot_property Caption vAlign=VAlign_Bottom");

        CompileAndSave(ctx, a5);
        VerifyIrSnapshot(ctx, a5);

        const string b5 = "/Game/Tests/UE5_0/Umg_Overlay1_B";
        ApplyDsl(ctx, "");
        StepOk(ctx, EditorCall(ctx, "save_asset", new { path = b5 }),
            "saved", "save_asset Umg_Overlay1_B");
        VerifyIrSnapshot(ctx, b5);
        VerifyIrSnapshot(ctx, a5, b5);
        ExpectSameWidgetIr(ctx, a5, b5, "Caption", slot: true);
    }
}

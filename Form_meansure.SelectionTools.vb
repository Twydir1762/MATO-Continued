Imports System.Drawing.Drawing2D

Partial Public Class Form_meansure
    Private Enum SelectionTool
        Off
        Cursor
        Lasso
        Brush
    End Enum

    Private ReadOnly selectionButton As New ToolStripButton("Selection")
    Private ReadOnly selectionBar As New ToolStrip With {.Dock = DockStyle.Top, .GripStyle = ToolStripGripStyle.Hidden, .Visible = False}
    Private ReadOnly cursorItem As New ToolStripButton("Selection cursor")
    Private ReadOnly lassoItem As New ToolStripButton("Lasso")
    Private ReadOnly brushItem As New ToolStripButton("Mask brush")
    Private ReadOnly tracingItem As New ToolStripButton("Show tracing") With {.CheckOnClick = True, .Checked = True}
    Private ReadOnly diameterLabel As New ToolStripLabel("Brush size")
    Private ReadOnly diameterSlider As New TrackBar With {.Minimum = 1, .Maximum = 150, .Value = 9, .TickStyle = TickStyle.None}
    Private ReadOnly diameterInput As New NumericUpDown With {.Minimum = 1, .Maximum = 150, .Value = 9}
    Private diameterSliderHost As ToolStripControlHost
    Private diameterInputHost As ToolStripControlHost
    Private selectionMode As SelectionTool
    Private hoverColor As Color = Color.Red
    Private activeMaskColor As Color = Color.LimeGreen
    Private brushWheelRemainder As Integer
    Private Const PickMaskHint As String = "Select a chromosome on the image or in the table."

    Private ReadOnly Property maskMode As Boolean
        Get
            Return selectionMode <> SelectionTool.Off
        End Get
    End Property

    Private ReadOnly Property brushMode As Boolean
        Get
            Return selectionMode = SelectionTool.Brush
        End Get
    End Property

    Private ReadOnly Property HideTracing As Boolean
        Get
            Return maskMode AndAlso Not tracingItem.Checked
        End Get
    End Property

    Private ReadOnly Property Diameter As Integer
        Get
            Return CInt(diameterInput.Value)
        End Get
    End Property

    Private Shared Sub ConfigureSelectionIcon(item As ToolStripButton, icon As Bitmap)
        item.Image = icon
        item.DisplayStyle = ToolStripItemDisplayStyle.Image
        item.ToolTipText = item.Text
        item.AccessibleName = item.Text
    End Sub

    Private Shared Function SelectionIcon(cursor As Boolean) As Bitmap
        Dim icon As New Bitmap(48, 48)
        Using g = Graphics.FromImage(icon), outline As New Pen(Color.FromArgb(68, 114, 196), 3),
              fill As New SolidBrush(Color.FromArgb(112, 173, 71))
            g.SmoothingMode = SmoothingMode.AntiAlias
            outline.LineJoin = LineJoin.Round
            If cursor Then
                Dim arrow As Point() = {New Point(11, 6), New Point(11, 39), New Point(20, 31),
                                        New Point(26, 43), New Point(32, 40), New Point(26, 28), New Point(38, 28)}
                g.FillPolygon(fill, arrow)
                g.DrawPolygon(outline, arrow)
            Else
                outline.DashStyle = DashStyle.Dash
                g.DrawRectangle(outline, 5, 5, 37, 37)
                Using chromosome As New Pen(fill.Color, 6) With {.StartCap = LineCap.Round, .EndCap = LineCap.Round}
                    g.DrawLine(chromosome, 16, 33, 23, 23)
                    g.DrawLine(chromosome, 25, 20, 31, 12)
                End Using
            End If
        End Using
        Return icon
    End Function

    Private Sub InitializeMaskTools()
        ConfigureSelectionIcon(selectionButton, SelectionIcon(False))
        ConfigureSelectionIcon(cursorItem, SelectionIcon(True))
        ConfigureSelectionIcon(lassoItem, MaskIcon(False))
        ConfigureSelectionIcon(brushItem, MaskIcon(True))
        cursorItem.ToolTipText &= " (1)"
        lassoItem.ToolTipText &= " (2)"
        brushItem.ToolTipText &= " (3)"
        ToolStrip1.Items.Insert(ToolStrip1.Items.IndexOf(editPointsButton) + 1, selectionButton)

        diameterSlider.AccessibleName = "Brush size slider"
        diameterInput.AccessibleName = "Brush size in image pixels"
        diameterSliderHost = New ToolStripControlHost(diameterSlider) With {.AutoSize = False, .Size = New Size(112, 26)}
        diameterInputHost = New ToolStripControlHost(diameterInput) With {.AutoSize = False, .Size = New Size(60, 26)}
        Dim colors As New ToolStripDropDownButton("Colors")
        colors.DropDownItems.Add("Line and mask hover…", Nothing, Sub() PickSelectionColor(True))
        colors.DropDownItems.Add("Active mask…", Nothing, Sub() PickSelectionColor(False))

        selectionBar.Name = "SelectionTools"
        selectionBar.ImageScalingSize = New Size(24, 24)
        selectionBar.Items.AddRange({cursorItem, lassoItem, brushItem, New ToolStripSeparator(),
                                    tracingItem, colors, diameterLabel, diameterSliderHost, diameterInputHost})
        Panel3.Controls.Add(selectionBar)
        selectionBar.SendToBack()

        AddHandler selectionButton.Click, Sub()
                                              If maskMode Then
                                                  EndMask()
                                              Else
                                                  StartSelection()
                                              End If
                                          End Sub
        AddHandler cursorItem.Click, Sub() SetSelectionTool(SelectionTool.Cursor)
        AddHandler lassoItem.Click, Sub() SetSelectionTool(SelectionTool.Lasso)
        AddHandler brushItem.Click, Sub() SetSelectionTool(SelectionTool.Brush)
        AddHandler tracingItem.CheckedChanged, Sub()
                                                  hoveredChromosome = 0
                                                  Picture.Invalidate()
                                              End Sub
        AddHandler diameterSlider.ValueChanged, Sub() diameterInput.Value = diameterSlider.Value
        AddHandler diameterInput.ValueChanged, Sub()
                                                   diameterSlider.Value = Diameter
                                                   If brushMode Then Picture.InvalidatePreview()
                                               End Sub
        AddHandler diameterInput.KeyDown, AddressOf BrushDiameterKeyDown
        AddHandler Picture.MouseCaptureChanged, Sub()
                                                   If Not Picture.Capture Then CancelMaskStroke()
                                               End Sub
        AddHandler Picture.MouseLeave, Sub()
                                          pointer = Nothing
                                          hoveredChromosome = 0
                                          If maskMode Then Picture.InvalidatePreview()
                                      End Sub
        AddHandler ListView1.SelectedIndexChanged, AddressOf SelectionRowChanged
        UpdateMaskTools()
    End Sub

    Private Sub PickSelectionColor(hover As Boolean)
        Using palette As New ColorDialog With {.Color = If(hover, hoverColor, activeMaskColor), .FullOpen = True}
            If palette.ShowDialog(Me) <> DialogResult.OK Then Return
            If hover Then
                hoverColor = palette.Color
            Else
                activeMaskColor = palette.Color
            End If
        End Using
        Picture.InvalidatePreview()
    End Sub

    Private Sub UpdateMaskTools()
        selectionButton.Visible = mode_type = 1
        selectionButton.Checked = maskMode
        selectionBar.Visible = maskMode
        Dim hasChromosome = ListView1.SelectedIndices.Count > 0
        cursorItem.Checked = selectionMode = SelectionTool.Cursor
        lassoItem.Checked = selectionMode = SelectionTool.Lasso
        brushItem.Checked = brushMode
        lassoItem.Enabled = hasChromosome
        brushItem.Enabled = hasChromosome
        diameterLabel.Available = brushMode
        diameterSliderHost.Available = brushMode
        diameterInputHost.Available = brushMode
    End Sub

    Private Sub StartSelection()
        EndPointEditing()
        StopWheelZoom()
        has_record = True
        bPictureBoxDragging = False
        in_meansure = False
        operate = "null"
        TS_Lines.Checked = False
        TS_Size.Checked = False
        ListView1.SelectedIndices.Clear()
        SetSelectionTool(SelectionTool.Cursor)
        Picture.Invalidate()
    End Sub

    Private Sub SetSelectionTool(tool As SelectionTool)
        If (tool = SelectionTool.Brush OrElse tool = SelectionTool.Lasso) AndAlso
           ListView1.SelectedIndices.Count = 0 Then Return
        CancelMaskStroke()
        selectionMode = tool
        hoveredChromosome = 0
        pointer = Nothing
        brushWheelRemainder = 0
        Picture.Cursor = If(tool = SelectionTool.Cursor, Cursors.Arrow, Cursors.Cross)
        UpdateMaskTools()
        UpdateMaskHint()
        Picture.InvalidatePreview()
    End Sub

    Private Sub SelectionRowChanged(sender As Object, e As EventArgs)
        If Not maskMode Then Return
        CancelMaskStroke()
        If ListView1.SelectedIndices.Count = 0 AndAlso selectionMode <> SelectionTool.Cursor Then
            SetSelectionTool(SelectionTool.Cursor)
            Return
        End If
        UpdateMaskTools()
        UpdateMaskHint()
        Picture.InvalidatePreview()
    End Sub

    Private Sub EndMask()
        If Not maskMode Then Return
        SetSelectionTool(SelectionTool.Off)
        Picture.Cursor = Cursors.Default
        ToolStripStatusLabel1.Text = ""
        Picture.Invalidate()
    End Sub

    Private Sub UpdateMaskHint()
        If ListView1.SelectedIndices.Count = 0 Then
            ToolStripStatusLabel1.Text = PickMaskHint
        Else
            Dim id = ListView1.SelectedIndices(0) + 1
            ToolStripStatusLabel1.Text = If(selectionMode = SelectionTool.Cursor, $"Chromosome {id}. Choose Lasso or Mask brush.",
                                             $"Chromosome {id}. Left adds, right erases. Enter returns to the selection cursor.")
        End If
    End Sub

    Private Sub BrushDiameterKeyDown(sender As Object, e As KeyEventArgs)
        If e.KeyCode <> Keys.Enter OrElse Not brushMode Then Return
        e.SuppressKeyPress = True
        ApplySelectionEdits()
    End Sub

    Private Sub ApplySelectionEdits()
        Dim typed As Integer
        If brushMode AndAlso diameterInput.ContainsFocus AndAlso Integer.TryParse(diameterInput.Text, typed) Then
            diameterInput.Value = Math.Clamp(typed, CInt(diameterInput.Minimum), CInt(diameterInput.Maximum))
        End If
        CommitMaskStroke()
        SetSelectionTool(SelectionTool.Cursor)
    End Sub

    Private Sub AdjustBrushDiameter(delta As Integer)
        brushWheelRemainder += delta
        Dim steps = brushWheelRemainder \ 120
        brushWheelRemainder = brushWheelRemainder Mod 120
        diameterInput.Value = Math.Clamp(Diameter + steps, CInt(diameterInput.Minimum), CInt(diameterInput.Maximum))
    End Sub
End Class

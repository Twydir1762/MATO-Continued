Imports System.Drawing.Drawing2D
Imports System.Runtime.InteropServices
Public Class Form_analysis


    'Dim drawBrush As New SolidBrush(System.Drawing.Color.Red)
    'Dim armPen As New System.Drawing.Pen(System.Drawing.Color.Black, 8)

    Dim draw_font As New Font("Arial", 12)
    Dim scale_pen As New Pen(Color.Black, 3)
    Dim axis_Pen As New Pen(Color.Black, 1)

    Private ReadOnly chromosomeBounds As New Dictionary(Of Integer, RectangleF)
    Private chromosomeDragControl As Control
    Private dragSource As Integer
    Private dragTarget As Integer
    Private WithEvents reportUpdateTimer As New Timer With {.Interval = 250}

    Private Const GetReportScrollPosition As Integer = &H4DD
    Private Const SetReportScrollPosition As Integer = &H4DE

    <DllImport("user32.dll", EntryPoint:="SendMessageW")>
    Private Shared Function SendScrollMessage(window As IntPtr, message As Integer, wParam As IntPtr, ByRef position As Point) As IntPtr
    End Function

    Private Const DiagramLabelGap As Integer = 8
    Private ReadOnly Property DiagramLabelHeight As Integer
        Get
            Return draw_font.Height + 4
        End Get
    End Property

    Private diagramZoomFactor As Single = 1

    Private Function DiagramGeometry(height As Integer) As (Zoom As Single, Axis As Integer, DefaultZoom As Single, MaximumZoom As Single)
        Dim centeredAxis = (height + 16) \ 2
        If sumarm <= 0 Then Return (0, centeredAxis, 0, 0)

        Dim longest As Single = 0
        Dim shortestArmExtent As Single = 0
        For pos = 1 To data_count
            Dim id = Range(pos)
            longest = Math.Max(longest, longarm(id))
            shortestArmExtent = Math.Max(shortestArmExtent, shortarm(id))
        Next
        If longest <= 0 Then Return (0, centeredAxis, 0, 0)

        Const topMargin As Integer = 50
        Dim bottomMargin = 2 * DiagramLabelHeight + DiagramLabelGap + 20
        Dim availableHeight = Math.Max(1, height - topMargin - bottomMargin)
        Dim maximumZoom = availableHeight * sumarm / (longest + shortestArmExtent)
        Dim defaultZoom = Math.Min(maximumZoom, Math.Max(1, centeredAxis - 60) * sumarm / longest)
        Dim zoom = Math.Min(maximumZoom, defaultZoom * diagramZoomFactor)
        Dim topAxis = topMargin + CInt(shortestArmExtent / sumarm * zoom)
        Dim bottomAxis = Math.Max(topAxis, height - bottomMargin - CInt(longest / sumarm * zoom))
        Dim axis = If(height > topMargin + bottomMargin, Math.Clamp(centeredAxis, topAxis, bottomAxis), centeredAxis)
        Return (zoom, axis, defaultZoom, maximumZoom)
    End Function

    Private Function DiagramZoom(height As Integer) As Single
        Return DiagramGeometry(height).Zoom
    End Function

    Private Sub ZoomDiagram(steps As Double)
        If dragSource <> 0 OrElse steps = 0 Then Return
        Dim geometry = DiagramGeometry(PictureBox1.Height)
        If geometry.DefaultZoom <= 0 Then Return
        Dim factor = geometry.Zoom / geometry.DefaultZoom * Math.Pow(1.2, steps)
        SetDiagramZoom(CSng(Math.Clamp(factor, 0.1, CDbl(geometry.MaximumZoom / geometry.DefaultZoom))))
    End Sub

    Private Sub SetDiagramZoom(factor As Single)
        diagramZoomFactor = factor
        PictureBox1.Invalidate()
    End Sub

    Private ReadOnly Property ScaleGutterWidth As Integer
        Get
            Return CInt(80 * DeviceDpi / 96.0)
        End Get
    End Property

    Private Sub DrawDiagramScale(canvas As Graphics, height As Integer, axis As Integer, zoom As Single)
        If zoom <= 0 OrElse scale_size <= 0 OrElse sumarm <= 0 Then Return
        Dim pixelsPerUnit = CDbl(zoom) / sumarm
        Dim labelHeight = draw_font.GetHeight(canvas)
        Const margin As Integer = 10
        Const labelGap As Integer = 4
        Dim minimumTop = margin + labelHeight + labelGap
        Dim maximumBottom = height - margin
        Dim available = maximumBottom - minimumTop
        If available < 1 Then Return

        Dim value = CDbl(scale_size)
        If value * pixelsPerUnit > available Then
            Dim limit = available / pixelsPerUnit
            Dim decade = Math.Pow(10, Math.Floor(Math.Log10(limit)))
            Dim proportion = limit / decade
            value = decade * If(proportion >= 5, 5, If(proportion >= 2, 2, 1))
        End If
        Dim length = value * pixelsPerUnit
        Dim top = CSng(Math.Clamp(axis - length / 2, CDbl(minimumTop), Math.Max(minimumTop, maximumBottom - length)))
        Dim bottom = CSng(top + length)
        Dim x = ScaleGutterWidth / 2.0F
        Dim unit = If(String.Equals(scale_unit, "um", StringComparison.OrdinalIgnoreCase), ChrW(&HB5) & "m", scale_unit)
        Dim caption = (value.ToString("G4") & " " & unit).TrimEnd()

        canvas.DrawLine(scale_pen, x, top, x, bottom)
        canvas.DrawLine(scale_pen, x - 5, top, x + 5, top)
        canvas.DrawLine(scale_pen, x - 5, bottom, x + 5, bottom)
        Using centered As New StringFormat With {.Alignment = StringAlignment.Center}
            canvas.DrawString(caption, draw_font, Brushes.Black, x, top - labelHeight - labelGap, centered)
        End Using
    End Sub

    Private Function MinimumDiagramSpacing() As Single
        Dim idWidth = TextRenderer.MeasureText(Math.Max(1, data_count).ToString(), draw_font, Size.Empty, TextFormatFlags.NoPadding).Width
        Return Math.Max(CSng(NumericUpDown3.Value) + 8, idWidth + 8)
    End Function

    Private Function DiagramWidth(withinGroup As Single) As Integer
        Return CInt((data_count + 1) * withinGroup + (data_count / Math.Max(1, times) + 1) * NumericUpDown2.Value + 30)
    End Function

    Private Function DiagramSpacing(imageWidth As Integer) As (Within As Single, Between As Single)
        Dim minimum = MinimumDiagramSpacing()
        Dim withinGroup = Math.Max(CSng(NumericUpDown1.Value), minimum)
        Dim factor = Math.Clamp((imageWidth - ScaleGutterWidth) / CDbl(DiagramWidth(withinGroup)), minimum / withinGroup, 1)
        Return (CSng(withinGroup * factor), CSng(NumericUpDown2.Value * factor))
    End Function

    Private Sub PaintKaryoType(ByVal tempgraphics As Graphics, ByVal image_width As Integer, ByVal image_height As Integer, Optional onScreen As Boolean = False)
        Dim geometry = DiagramGeometry(image_height)
        Dim axisY = geometry.Axis
        Dim shortBase = axisY - 3
        Dim longBase = axisY + 3
        Dim zoom_radio = geometry.Zoom
        Dim gutter = ScaleGutterWidth
        Dim spacing = DiagramSpacing(image_width)
        Dim withinGroup = spacing.Within
        Dim betweenGroups = spacing.Between
        Dim ploidy = Math.Max(1, times)
        '显示标尺
        tempgraphics.SmoothingMode = SmoothingMode.AntiAlias

        Dim suiPen As New Pen(Color.FromArgb(brush_circle.Color.R, brush_circle.Color.G, brush_circle.Color.B), NumericUpDown3.Value)
        Dim bPen As New Pen(Color.Gray, NumericUpDown3.Value)
        tempgraphics.FillRectangle(Brushes.White, 0, 0, image_width, image_height)
        DrawDiagramScale(tempgraphics, image_height, axisY, zoom_radio)
        tempgraphics.DrawLine(axis_Pen, gutter, axisY, image_width, axisY)

        If data_count > 0 AndAlso zoom_radio > 0 Then
            Dim centers(data_count - 1) As Single
            Dim averageLabels As New List(Of (Group As Integer, Center As Single))
            Dim bottomOfArms = longBase
            Dim nextstep As Single = 0
            Dim typeL As Integer = 0, typeS As Integer = 0
            Dim show_sat(3) As Integer
            show_sat(1) = 0
            show_sat(2) = 0
            show_sat(3) = 0
            For i As Integer = 1 To data_count
                Dim x, yl, ys As Integer
                x = gutter + i * withinGroup + nextstep
                If i Mod ploidy = 0 Then
                    nextstep = nextstep + betweenGroups
                End If

                yl = longarm(Range(i)) / (sumarm) * zoom_radio
                ys = shortarm(Range(i)) / (sumarm) * zoom_radio

                If MenuItem2.Checked Then
                    If bchrom_list(Range(i)) = False Then
                        If i Mod ploidy = 0 Then
                            x = x - (i - 1) * withinGroup + nextstep
                            typeL = CInt((yl + typeL) / ploidy)
                            typeS = CInt((ys + typeS) / ploidy)
                            show_sat(suiarm(Range(i))) = 1
                            tempgraphics.DrawLine(New Pen(Color.FromArgb(pen_arm_2.Color.R, pen_arm_2.Color.G, pen_arm_2.Color.B), NumericUpDown3.Value), x, shortBase - typeS, x, shortBase)
                            tempgraphics.DrawLine(New Pen(Color.FromArgb(pen_arm_1.Color.R, pen_arm_1.Color.G, pen_arm_1.Color.B), NumericUpDown3.Value), x, longBase, x, longBase + typeL)
                            If show_sat(1) = 1 Then
                                tempgraphics.DrawLine(suiPen, x, longBase + typeL + 2, x, longBase + typeL + 7)
                            End If
                            If show_sat(2) = 1 Then
                                tempgraphics.DrawLine(suiPen, x, shortBase - typeS - 7, x, shortBase - typeS - 2)
                            End If
                            If show_sat(3) = 1 Then
                                tempgraphics.DrawLine(suiPen, x, shortBase, x, longBase)
                            End If
                            bottomOfArms = Math.Max(bottomOfArms, longBase + typeL + If(show_sat(1) = 1, 7, 0))
                            averageLabels.Add((i \ ploidy, x))
                            typeL = 0
                            typeS = 0
                            show_sat(1) = 0
                            show_sat(2) = 0
                            show_sat(3) = 0
                        Else
                            typeL = yl + typeL
                            typeS = ys + typeS
                            show_sat(suiarm(Range(i))) = 1
                        End If
                    End If

                Else
                    centers(i - 1) = x
                    Dim hasLongSatellite = Not bchrom_list(Range(i)) AndAlso suiarm(Range(i)) = 1
                    bottomOfArms = Math.Max(bottomOfArms, longBase + yl + If(hasLongSatellite, 7, 0))
                    If onScreen Then
                        Dim top = Math.Min(Math.Min(shortBase, shortBase - ys), Math.Min(longBase, longBase + yl))
                        Dim bottom = Math.Max(Math.Max(shortBase, shortBase - ys), Math.Max(longBase, longBase + yl))
                        Dim halfWidth = CSng(NumericUpDown3.Value / 2) + 3
                        chromosomeBounds(i) = RectangleF.FromLTRB(x - halfWidth, top - 3, x + halfWidth, bottom + 3)
                    End If
                    If bchrom_list(Range(i)) = False Then
                        If suiarm(Range(i)) = 0 Then
                            tempgraphics.DrawLine(New Pen(Color.FromArgb(pen_arm_2.Color.R, pen_arm_2.Color.G, pen_arm_2.Color.B), NumericUpDown3.Value), x, shortBase - ys, x, shortBase)
                            tempgraphics.DrawLine(New Pen(Color.FromArgb(pen_arm_1.Color.R, pen_arm_1.Color.G, pen_arm_1.Color.B), NumericUpDown3.Value), x, longBase, x, longBase + yl)
                        Else
                            tempgraphics.DrawLine(New Pen(Color.FromArgb(pen_arm_2.Color.R, pen_arm_2.Color.G, pen_arm_2.Color.B), NumericUpDown3.Value), x, shortBase - ys, x, shortBase)
                            tempgraphics.DrawLine(New Pen(Color.FromArgb(pen_arm_1.Color.R, pen_arm_1.Color.G, pen_arm_1.Color.B), NumericUpDown3.Value), x, longBase, x, longBase + yl)
                            If suiarm(Range(i)) = 1 Then
                                tempgraphics.DrawLine(suiPen, x, longBase + yl + 2, x, longBase + yl + 7)
                            End If
                            If suiarm(Range(i)) = 2 Then
                                tempgraphics.DrawLine(suiPen, x, shortBase - ys - 7, x, shortBase - ys - 2)
                            End If
                            If suiarm(Range(i)) = 3 Then
                                tempgraphics.DrawLine(suiPen, x, shortBase, x, longBase)
                            End If
                        End If
                    Else
                        tempgraphics.DrawLine(bPen, x, shortBase - ys, x, shortBase)
                        tempgraphics.DrawLine(bPen, x, longBase, x, longBase + yl)

                    End If
                End If

            Next

            Dim idLabelTop = bottomOfArms + DiagramLabelGap
            Using centered As New StringFormat With {.Alignment = StringAlignment.Center}
                If MenuItem2.Checked Then
                    For Each label In averageLabels
                        tempgraphics.DrawString(label.Group.ToString(), draw_font, Brushes.Black, label.Center, idLabelTop, centered)
                    Next
                Else
                    For pos = 0 To centers.Length - 1
                        tempgraphics.DrawString(Range(pos + 1).ToString(), draw_font, Brushes.Black, centers(pos), idLabelTop, centered)
                    Next

                    Dim ruleY = idLabelTop + DiagramLabelHeight
                    Dim halfCell = withinGroup / 2.0F - 4
                    For first = 0 To centers.Length - 1 Step ploidy
                        Dim last = Math.Min(first + ploidy - 1, centers.Length - 1)
                        tempgraphics.DrawLine(axis_Pen, centers(first) - halfCell, ruleY, centers(last) + halfCell, ruleY)
                        Dim groupCenter = (centers(first) + centers(last)) / 2.0F
                        tempgraphics.DrawString((first \ ploidy + 1).ToString(), draw_font, Brushes.Black, groupCenter, ruleY + 2, centered)
                    Next
                End If
            End Using
        End If
    End Sub

    Private Sub Form5_Closing(ByVal sender As Object, ByVal e As System.ComponentModel.CancelEventArgs) Handles MyBase.Closing
        e.Cancel = True
        Me.Hide()
    End Sub
    Private Sub TrackBar1_Scroll(ByVal sender As System.Object, ByVal e As System.EventArgs)
        PictureBox1.Refresh()
    End Sub


    Private Sub TrackBar2_Scroll(ByVal sender As System.Object, ByVal e As System.EventArgs)
        PictureBox1.Refresh()
    End Sub

    Private Sub Button1_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles Button1.Click
        Dim firstId As Integer, secondId As Integer
        If Integer.TryParse(TextBox1.Text, firstId) AndAlso firstId > 0 AndAlso
            Integer.TryParse(TextBox2.Text, secondId) AndAlso secondId > 0 Then
            Dim first = Array.IndexOf(Range, firstId, 1, data_count)
            Dim second = Array.IndexOf(Range, secondId, 1, data_count)
            If first > 0 AndAlso second > 0 Then
                SwapChromosomes(first, second)
                Return
            End If
        End If
        MsgBox("Please enter two chromosome IDs.")
    End Sub

    Private Sub SwapChromosomes(first As Integer, second As Integer)
        If first = second Then Return
        Dim chromosome = Range(first)
        Range(first) = Range(second)
        Range(second) = chromosome
        If CheckBox1.Checked Then ReRange()
        LayoutPhotos()
        PictureBox1.Invalidate()
        reportUpdateTimer.Stop()
        reportUpdateTimer.Start()
    End Sub

    Private Sub ReportUpdateTick(sender As Object, e As EventArgs) Handles reportUpdateTimer.Tick
        If dragSource <> 0 Then Return
        FlushPendingReport()
    End Sub

    Friend Sub CancelPendingReport()
        reportUpdateTimer.Stop()
    End Sub

    Friend Sub FlushPendingReport()
        If Not reportUpdateTimer.Enabled Then Return
        CancelPendingReport()
        info()
    End Sub

    Friend Sub SetReportText(report As String)
        CancelPendingReport()
        If Not RichTextBox1.IsHandleCreated Then
            RichTextBox1.Text = report
            Return
        End If

        Dim window = RichTextBox1.Handle
        Dim scroll As Point
        SendScrollMessage(window, GetReportScrollPosition, IntPtr.Zero, scroll)
        Dim start = RichTextBox1.SelectionStart
        Dim length = RichTextBox1.SelectionLength
        RichTextBox1.Text = report
        start = Math.Min(start, RichTextBox1.TextLength)
        RichTextBox1.Select(start, Math.Min(length, RichTextBox1.TextLength - start))
        SendScrollMessage(window, SetReportScrollPosition, IntPtr.Zero, scroll)
    End Sub

    Private Sub DisposeReportTimer(sender As Object, e As EventArgs) Handles MyBase.Disposed
        reportUpdateTimer.Dispose()
    End Sub

    Private Sub Form5_Load(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles MyBase.Load
        InitializeKaryogram()
        ResizeDiagram()
    End Sub

    Private Sub ResizeDiagram()
        If PictureBox1.Parent IsNot diagrams.Panel1 Then Return
        Dim viewport = diagrams.Panel1.Size
        Dim minimum = MinimumDiagramSpacing()
        Dim withinGroup = Math.Max(minimum, CSng(NumericUpDown1.Value))
        Dim minimumWidth = CInt(Math.Ceiling(DiagramWidth(withinGroup) * minimum / withinGroup))
        Dim width = Math.Max(viewport.Width, ScaleGutterWidth + minimumWidth)
        Dim height = viewport.Height - If(width > viewport.Width, SystemInformation.HorizontalScrollBarHeight, 0)
        PictureBox1.Size = New Size(Math.Max(1, width), Math.Max(1, height))
        LayoutPhotos()
        PictureBox1.Invalidate()
    End Sub

    Private Sub GroupAveragesChanged(sender As Object, e As EventArgs) Handles MenuItem2.CheckedChanged
        PictureBox1.Invalidate()
    End Sub

    Private Sub MenuItem3_Click(ByVal sender As Object, ByVal e As EventArgs) Handles MenuItem3.Click
        Me.Refresh()
    End Sub

    Private Sub SaveAnalysisPng(filename As String, size As Size, render As Action(Of Graphics))
        If size.Width <= 0 OrElse size.Height <= 0 Then Return
        Using dialog As New SaveFileDialog With {
            .Filter = "PNG (*.png)|*.png", .DefaultExt = "png", .FileName = filename
        }
            If dialog.ShowDialog(Me) <> DialogResult.OK Then Return
            Using bitmap As New Bitmap(size.Width, size.Height)
                Using canvas = Graphics.FromImage(bitmap)
                    render(canvas)
                End Using
                bitmap.Save(dialog.FileName, Imaging.ImageFormat.Png)
            End Using
        End Using
    End Sub

    Private Sub Form5_VisibleChanged(ByVal sender As Object, ByVal e As EventArgs) Handles MyBase.VisibleChanged
        If Visible = True And data_count > 1 And PictureBox1.Height > 40 Then
            ResizeDiagram()
            PictureBox1.Refresh
            info
        End If
    End Sub

    Private Sub PictureBox1_HandleDestroyed(ByVal sender As Object, ByVal e As System.EventArgs) Handles PictureBox1.HandleDestroyed

    End Sub



    Private Sub PictureBox1_Paint(sender As Object, e As PaintEventArgs) Handles PictureBox1.Paint
        chromosomeBounds.Clear()
        If PictureBox1.Height <= 10 Then Return
        PaintKaryoType(e.Graphics, PictureBox1.Width, PictureBox1.Height, onScreen:=True)
        Dim bounds As RectangleF
        If chromosomeBounds.TryGetValue(dragSource, bounds) Then DrawDragOutline(e.Graphics, bounds, isSource:=True)
        If chromosomeBounds.TryGetValue(dragTarget, bounds) Then DrawDragOutline(e.Graphics, bounds, isSource:=False)
    End Sub

    Private Shared Sub DrawDragOutline(canvas As Graphics, bounds As RectangleF, isSource As Boolean)
        Using outline As New Pen(Color.Red, 2) With {.DashStyle = If(isSource, DashStyle.Solid, DashStyle.Dash)}
            canvas.DrawRectangle(outline, bounds.X, bounds.Y, bounds.Width, bounds.Height)
        End Using
    End Sub

    Private Function ChromosomeAt(location As Point, dropping As Boolean) As Integer
        If MenuItem2.Checked OrElse Not PictureBox1.ClientRectangle.Contains(location) Then Return 0
        Dim panelLocation = New Point(location.X + PictureBox1.Left, location.Y + PictureBox1.Top)
        If Not PictureBox1.Parent.ClientRectangle.Contains(panelLocation) Then Return 0
        Dim position As Integer = 0
        Dim nearest As Single = Single.MaxValue
        Dim halfSpacing = If(dropping, DiagramSpacing(PictureBox1.Width).Within / 2.0F, 0)
        For Each entry In chromosomeBounds
            Dim bounds = entry.Value
            If dropping Then
                Dim center = bounds.Left + bounds.Width / 2
                bounds = RectangleF.FromLTRB(center - halfSpacing, 45, center + halfSpacing, PictureBox1.Height - 34)
            End If
            If Not bounds.Contains(location) Then Continue For
            Dim distance = Math.Abs(location.X - bounds.Left - bounds.Width / 2)
            If distance >= nearest Then Continue For
            nearest = distance
            position = entry.Key
        Next
        Return position
    End Function

    Private Function DragPosition(view As Control, location As Point, dropping As Boolean) As Integer
        Return If(view Is PictureBox1, ChromosomeAt(location, dropping), PhotoPosition(location))
    End Function

    Private Sub ChromosomeDragMouseDown(sender As Object, e As MouseEventArgs) Handles PictureBox1.MouseDown
        If e.Button <> MouseButtons.Left OrElse chromosomeDragControl IsNot Nothing Then Return
        Dim view = DirectCast(sender, Control)
        Dim source = DragPosition(view, e.Location, dropping:=False)
        If source = 0 Then Return
        chromosomeDragControl = view
        dragSource = source
        view.Capture = True
        view.Cursor = Cursors.SizeAll
        InvalidateDragOutlines()
    End Sub

    Private Sub ChromosomeDragMouseMove(sender As Object, e As MouseEventArgs) Handles PictureBox1.MouseMove
        Dim view = DirectCast(sender, Control)
        If chromosomeDragControl Is Nothing AndAlso view Is PictureBox1 Then
            PictureBox1.Cursor = If(ChromosomeAt(e.Location, dropping:=False) > 0, Cursors.Hand, Cursors.Default)
        End If
        If chromosomeDragControl IsNot view Then Return
        Dim target = DragPosition(view, e.Location, dropping:=True)
        If target = dragSource Then target = 0
        If target = dragTarget Then Return
        dragTarget = target
        InvalidateDragOutlines()
    End Sub

    Private Sub ChromosomeDragMouseUp(sender As Object, e As MouseEventArgs) Handles PictureBox1.MouseUp
        If e.Button <> MouseButtons.Left OrElse chromosomeDragControl IsNot sender Then Return
        Dim source = dragSource
        Dim destination = DragPosition(chromosomeDragControl, e.Location, dropping:=True)
        EndChromosomeDrag()
        If destination > 0 Then SwapChromosomes(source, destination)
    End Sub

    Private Sub ChromosomeDragCaptureChanged(sender As Object, e As EventArgs) Handles PictureBox1.MouseCaptureChanged
        If chromosomeDragControl Is sender AndAlso Not chromosomeDragControl.Capture Then EndChromosomeDrag()
    End Sub

    Protected Overrides Function ProcessCmdKey(ByRef message As Message, keyData As Keys) As Boolean
        If keyData = Keys.Escape AndAlso chromosomeDragControl IsNot Nothing Then
            EndChromosomeDrag()
            Return True
        End If
        Return MyBase.ProcessCmdKey(message, keyData)
    End Function

    Private Sub EndChromosomeDrag()
        Dim view = chromosomeDragControl
        chromosomeDragControl = Nothing
        dragSource = 0
        dragTarget = 0
        view.Capture = False
        view.Cursor = Cursors.Default
        InvalidateDragOutlines()
    End Sub

    Private Sub InvalidateDragOutlines()
        If PictureBox1.Visible Then PictureBox1.Invalidate()
        If photos.Visible Then photos.Invalidate()
    End Sub

    Private Sub SaveResultToolStripMenuItem_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles SaveResultToolStripMenuItem.Click, MenuItem1.Click
        Dim sfd As New SaveFileDialog
        sfd.Filter = "Table format File(*.xls)|*.xls;*.xls|Text Files(*.txt)|*.txt;*.TXT|ALL Files(*.*)|*.*"
        sfd.FileName = ""
        sfd.DefaultExt = ".xls"
        sfd.CheckPathExists = True
        Dim resultdialog As DialogResult = sfd.ShowDialog()
        If resultdialog = DialogResult.OK Then
            FlushPendingReport()
            RichTextBox1.SaveFile(sfd.FileName, RichTextBoxStreamType.PlainText)
        End If
    End Sub

    Private Sub ExportIdiogram(sender As Object, e As EventArgs) Handles SaveGraphicToolStripMenuItem.Click, MenuItem4.Click
        Dim size = PictureBox1.Size
        SaveAnalysisPng("idiogram.png", size, Sub(canvas) PaintKaryoType(canvas, size.Width, size.Height))
    End Sub

    Private Sub IdiogramVisibilityChanged(sender As Object, e As EventArgs) Handles IdiogramToolStripMenuItem.CheckedChanged
        ApplyDiagramVisibility()
    End Sub

    Public Function get_zoom_radio(ByVal image_height As Single) As Single
        If sumarm <= 0 Then Return 0
        Dim max_long_arm As Single = 0
        For i As Integer = 1 To data_count
            If max_long_arm < longarm(Range(i)) / (sumarm) Then
                max_long_arm = longarm(Range(i)) / (sumarm)
            End If
        Next
        Return If(max_long_arm > 0, image_height / max_long_arm, 0)
    End Function
    Private Sub Button2_Click(sender As Object, e As EventArgs) Handles Button2.Click

        ResizeDiagram()
        PictureBox1.Refresh()
    End Sub
End Class

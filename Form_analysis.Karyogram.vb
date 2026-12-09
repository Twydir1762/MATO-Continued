Imports System.Drawing.Drawing2D

Partial Public Class Form_analysis
    Implements IMessageFilter
    Private ReadOnly diagrams As New SplitContainer With {.Dock = DockStyle.Fill}
    Private ReadOnly photos As New PictureBox With {.BackColor = Color.White, .Dock = DockStyle.Fill}
    Private ReadOnly photoScroll As New HScrollBar With {.Dock = DockStyle.Bottom, .Enabled = False}
    Private ReadOnly photoVerticalScroll As New VScrollBar With {.Dock = DockStyle.Right, .Enabled = False}
    Private ReadOnly showPhotos As New ToolStripMenuItem("Karyogram") With {.CheckOnClick = True}
    Private ReadOnly grayPhotos As New ToolStripMenuItem("Gray Scale") With {.CheckOnClick = True}
    Private ReadOnly savePhotos As New ToolStripMenuItem("Karyogram as PNG...")
    Private ReadOnly cutouts As New Dictionary(Of Integer, Bitmap)
    Private ReadOnly grayCutouts As New Dictionary(Of Integer, Bitmap)
    Private ReadOnly centromeres As New Dictionary(Of Integer, Single)
    Private upperExtent As Single
    Private lowerExtent As Single
    Private widestPhoto As Integer
    Private photoCells As Rectangle() = Array.Empty(Of Rectangle)()
    Private photoContentWidth As Integer
    Private photoContentHeight As Integer
    Private photoImageHeight As Integer
    Private photoLabelHeight As Integer
    Private requestedPhotoScale As Single?
    Private fitPhotoWidth As Boolean
    Friend Property ChineseAnalysisMenus As Boolean
    Private analysisWheelFilterAttached As Boolean
    Private photoScale As Single
    Private photoDrag As Integer
    Private photoDrop As Integer
    Private hasMasks As Boolean
    Private Const GroupGap As Integer = 12
    Private Const PhotoRowGap As Integer = 12
    Private Const MinimumMultirowImageHeight As Integer = 72
    Private Const PhotoMargin As Integer = 8
    Private Const PhotoLabelGap As Integer = 5
    Private Const MinimumPhotoCellWidth As Integer = 42

    Private Sub InitializeKaryogram()
        SplitContainer1.Panel1.AutoScroll = False
        SplitContainer1.Panel1.Controls.Add(diagrams)
        diagrams.Panel1.AutoScroll = True
        diagrams.Panel1.Controls.Add(PictureBox1)
        diagrams.Panel2.BackColor = Color.White
        diagrams.Panel2.Controls.Add(photos)
        diagrams.Panel2.Controls.Add(photoVerticalScroll)
        diagrams.Panel2.Controls.Add(photoScroll)
        diagrams.SplitterDistance = diagrams.Width \ 2
        diagrams.Panel1MinSize = 100
        diagrams.Panel2MinSize = 100
        InitializeAnalysisMenus()
        AddHandler grayPhotos.CheckedChanged, Sub() meansureform.GrayScaleToolStripMenuItem.Checked = grayPhotos.Checked
        UpdatePhotoGrayscale()
        AddHandler showPhotos.CheckedChanged, Sub() ApplyDiagramVisibility()
        AddHandler savePhotos.Click, AddressOf ExportPhotos
        AddHandler diagrams.Panel1.SizeChanged, AddressOf ResizeDiagram
        AddHandler photos.ClientSizeChanged, Sub() LayoutPhotos()
        AddHandler photoScroll.ValueChanged, Sub() photos.Invalidate()
        AddHandler photoVerticalScroll.ValueChanged, Sub() photos.Invalidate()
        AddHandler photoRows.ValueChanged, Sub() LayoutPhotos()
        AddHandler photos.Paint, Sub(sender, e) PaintPhotos(e.Graphics, True)
        AddHandler photos.MouseDown, Sub(sender, e)
                                         If e.Button <> MouseButtons.Left Then Return
                                         photoDrag = PhotoPosition(e.Location)
                                         photos.Capture = photoDrag > 0
                                         photos.Invalidate()
                                     End Sub
        AddHandler photos.MouseMove, Sub(sender, e)
                                         If photoDrag = 0 Then Return
                                         photoDrop = PhotoPosition(e.Location)
                                         photos.Invalidate()
                                     End Sub
        AddHandler photos.MouseUp, Sub(sender, e)
                                       Dim source = photoDrag
                                       Dim target = PhotoPosition(e.Location)
                                       photos.Capture = False
                                       If source > 0 AndAlso target > 0 Then SwapChromosomes(source, target)
                                   End Sub
        AddHandler photos.MouseCaptureChanged, Sub()
                                                   photoDrag = 0
                                                   photoDrop = 0
                                                   photos.Invalidate()
                                               End Sub
        ApplyDiagramVisibility()
        AddHandler Me.Activated, Sub() RefreshPhotos()
        AddHandler Me.VisibleChanged, Sub() AttachAnalysisWheelFilter(Visible)
        AddHandler Me.Disposed, Sub()
                                    AttachAnalysisWheelFilter(False)
                                    ClearPhotos()
                                End Sub
        AttachAnalysisWheelFilter(Visible)
        RefreshPhotos()
    End Sub

    Private Sub PhotoRowsKeyDown(sender As Object, e As KeyEventArgs) Handles photoRows.KeyDown
        If e.KeyCode <> Keys.Enter Then Return
        e.SuppressKeyPress = True
        LayoutPhotos()
    End Sub

    Private Sub InitializeAnalysisMenus()
        showPhotos.Text = If(ChineseAnalysisMenus, "???", "Karyogram")
        grayPhotos.Text = If(ChineseAnalysisMenus, "??", "Gray Scale")
        savePhotos.Text = If(ChineseAnalysisMenus, "??? (PNG)...", "Karyogram as PNG...")
        ViewToolStripMenuItem.DropDownItems.AddRange({showPhotos, grayPhotos, MenuItem2})
        SaveToolStripMenuItem.DropDownItems.Insert(1, savePhotos)
        SaveToolStripMenuItem.DropDownItems.Insert(2, New ToolStripSeparator())

        Dim settings As New ToolStripMenuItem(If(ChineseAnalysisMenus, "??", "Settings"))
        Dim diagramZoomMenu As New ToolStripMenuItem(If(ChineseAnalysisMenus, "??????", "Ideogram zoom"))
        Dim photoZoomMenu As New ToolStripMenuItem(If(ChineseAnalysisMenus, "?????", "Karyogram zoom"))
        AddZoomOptions(diagramZoomMenu, AddressOf ZoomDiagram, Sub() SetDiagramZoom(1))
        AddZoomOptions(photoZoomMenu,
                       Sub(steps) ZoomPhotos(New Point(photos.ClientSize.Width \ 2, photos.ClientSize.Height \ 2), steps),
                       Sub() ResetPhotoZoom(fitWidth:=False))
        photoZoomMenu.DropDownItems.Add(If(ChineseAnalysisMenus, "????", "Fit width"), Nothing, Sub() ResetPhotoZoom(fitWidth:=True))
        photoZoomMenu.DropDownItems.Add(If(ChineseAnalysisMenus, "??????????", "Match current idiogram scale"), Nothing, Sub() MatchDiagramScale())
        settings.DropDownItems.AddRange({diagramZoomMenu, photoZoomMenu})
        MenuStrip1.Items.Add(settings)
        AddHandler settings.DropDownOpening, Sub()
                                                diagramZoomMenu.Enabled = IdiogramToolStripMenuItem.Checked
                                                photoZoomMenu.Enabled = showPhotos.Checked
                                            End Sub
    End Sub

    Private Sub AddZoomOptions(menu As ToolStripMenuItem, zoom As Action(Of Double), reset As Action)
        menu.DropDownItems.Add(If(ChineseAnalysisMenus, "??", "Zoom in"), Nothing, Sub() zoom(1))
        menu.DropDownItems.Add(If(ChineseAnalysisMenus, "??", "Zoom out"), Nothing, Sub() zoom(-1))
        menu.DropDownItems.Add(If(ChineseAnalysisMenus, "????", "Reset zoom"), Nothing, Sub() reset())
    End Sub

    Private Sub ApplyDiagramVisibility()
        If diagrams.Parent Is Nothing Then Return
        Dim showDiagram = IdiogramToolStripMenuItem.Checked
        Dim showKaryogram = showPhotos.Checked
        If Not showDiagram AndAlso Not showKaryogram Then
            SplitContainer1.Panel1Collapsed = True
            Return
        End If
        SplitContainer1.Panel1Collapsed = False
        If showDiagram Then diagrams.Panel1Collapsed = False
        If showKaryogram Then diagrams.Panel2Collapsed = False
        If Not showDiagram Then diagrams.Panel1Collapsed = True
        If Not showKaryogram Then diagrams.Panel2Collapsed = True
        ResizeDiagram()
    End Sub

    Friend Sub UpdatePhotoGrayscale()
        grayPhotos.Checked = meansureform.GrayScaleToolStripMenuItem.Checked
        photos.Invalidate()
    End Sub

    Private Sub ClearPhotos()
        For Each photo In cutouts.Values
            photo.Dispose()
        Next
        cutouts.Clear()
        For Each photo In grayCutouts.Values
            photo.Dispose()
        Next
        grayCutouts.Clear()
        centromeres.Clear()
    End Sub

    Friend Sub RefreshPhotos()
        If photos.Parent Is Nothing Then Return
        ClearPhotos()
        For id = 1 To data_count
            Dim group = TryCast(points_group(id), my_points)
            If group Is Nothing Then Continue For
            Dim axisY As Single
            Dim crop = group.MaskedPhoto(meansureform.Picture.Image, axisY)
            If crop IsNot Nothing Then
                cutouts.Add(id, crop)
                centromeres.Add(id, axisY)
            End If
        Next
        Dim anyMasks = cutouts.Count > 0
        If hasMasks <> anyMasks Then showPhotos.Checked = anyMasks
        hasMasks = anyMasks
        savePhotos.Enabled = anyMasks
        LayoutPhotos()
    End Sub

    Private Sub LayoutPhotos()
        If SplitContainer1.Panel1Collapsed OrElse diagrams.Panel2Collapsed OrElse photos.Parent Is Nothing Then Return
        LayoutPhotoRow()
    End Sub

    Private Sub LayoutPhotoRow()
        Dim ploidy = Math.Max(1, times)
        Dim groupCount = (data_count + ploidy - 1) \ ploidy
        Dim groupsByRow = PhotoGroupsByRow(groupCount, CInt(photoRows.Value))
        Dim rows = groupsByRow.Length
        Dim columns = Math.Min(data_count, groupsByRow(0) * ploidy)
        photoLabelHeight = Font.Height + 6
        Dim labelsHeight = 2 * photoLabelHeight + PhotoLabelGap
        Dim rowGaps = (rows - 1) * PhotoRowGap
        Dim availableHeight = photos.ClientSize.Height - 2 * PhotoMargin - rowGaps
        Dim minimumImageHeight = If(rows = 1, Font.Height, MinimumMultirowImageHeight)
        photoImageHeight = Math.Max(minimumImageHeight, availableHeight \ rows - labelsHeight)
        Dim rowHeight = photoImageHeight + labelsHeight
        photoContentHeight = 2 * PhotoMargin + rows * rowHeight + rowGaps
        upperExtent = 0
        lowerExtent = 0
        widestPhoto = 0
        If cutouts.Count > 0 Then
            widestPhoto = cutouts.Values.Max(Function(photo) photo.Width)
            upperExtent = centromeres.Values.Max()
            lowerExtent = cutouts.Max(Function(pair) pair.Value.Height - centromeres(pair.Key))
        End If

        Dim defaultScale = PixelsPerSourcePixel(DiagramGeometry(PictureBox1.Height).DefaultZoom)
        Dim maxScale As Single = If(upperExtent + lowerExtent > 0, photoImageHeight / (upperExtent + lowerExtent), defaultScale)
        photoScale = Math.Min(requestedPhotoScale.GetValueOrDefault(defaultScale), maxScale)
        If fitPhotoWidth AndAlso PhotoRowWidth(maxScale, columns, groupsByRow(0)) > photos.ClientSize.Width Then
            Dim low As Single = 0
            Dim high = maxScale
            For i = 1 To 16
                Dim middle = (low + high) / 2
                If PhotoRowWidth(middle, columns, groupsByRow(0)) <= photos.ClientSize.Width Then
                    low = middle
                Else
                    high = middle
                End If
            Next
            photoScale = Math.Max(Math.Min(0.01F, maxScale), low)
        ElseIf fitPhotoWidth Then
            photoScale = maxScale
        End If

        photoCells = New Rectangle(data_count - 1) {}
        Dim width = PhotoCellWidth(photoScale)
        Dim position = 0
        For row = 0 To rows - 1
            Dim x = PhotoMargin
            Dim y = PhotoMargin + row * (rowHeight + PhotoRowGap)
            For group = 1 To groupsByRow(row)
                If group > 1 Then x += GroupGap
                For member = 1 To Math.Min(ploidy, data_count - position)
                    photoCells(position) = New Rectangle(x, y, width, rowHeight)
                    position += 1
                    x += width
                Next
            Next
        Next
        photoContentWidth = PhotoRowWidth(photoScale, columns, groupsByRow(0))
        LayoutPhotoScrollbar(photoScroll, photoContentWidth, photos.ClientSize.Width, MinimumPhotoCellWidth)
        LayoutPhotoScrollbar(photoVerticalScroll, photoContentHeight, photos.ClientSize.Height, rowHeight)
        photos.Invalidate()
    End Sub

    Private Shared Function PhotoGroupsByRow(groupCount As Integer, requestedRows As Integer) As Integer()
        Dim rows = Math.Max(1, Math.Min(groupCount, requestedRows))
        Dim capacity = (groupCount + rows - 1) \ rows
        Dim groups(rows - 1) As Integer
        Dim remaining = groupCount
        For row = 0 To rows - 1
            groups(row) = Math.Min(capacity, remaining - (rows - row - 1))
            remaining -= groups(row)
        Next
        Return groups
    End Function

    Private Shared Sub LayoutPhotoScrollbar(bar As ScrollBar, contentSize As Integer, visibleSize As Integer, stepSize As Integer)
        Dim viewport = Math.Max(1, visibleSize)
        Dim limit = Math.Max(0, contentSize - viewport)
        bar.Value = Math.Min(bar.Value, limit)
        bar.Maximum = Math.Max(0, contentSize - 1)
        bar.LargeChange = viewport
        bar.SmallChange = Math.Max(1, stepSize)
        bar.Enabled = limit > 0
    End Sub

    Private Function PhotoCellWidth(scale As Single) As Integer
        Return Math.Max(MinimumPhotoCellWidth, CInt(Math.Ceiling(widestPhoto * scale)) + 12)
    End Function

    Private Function PhotoRowWidth(scale As Single, columns As Integer, groupCount As Integer) As Integer
        Return 2 * PhotoMargin + Math.Max(0, groupCount - 1) * GroupGap + columns * PhotoCellWidth(scale)
    End Function

    Private Function PhotoCell(position As Integer) As Rectangle
        Return photoCells(position - 1)
    End Function

    Private Function PhotoPosition(p As Point) As Integer
        If Not photos.ClientRectangle.Contains(p) Then Return 0
        p.Offset(photoScroll.Value, photoVerticalScroll.Value)
        For pos = 1 To photoCells.Length
            If PhotoCell(pos).Contains(p) Then Return pos
        Next
        Return 0
    End Function

    Private Sub ResetPhotoZoom(fitWidth As Boolean)
        requestedPhotoScale = Nothing
        fitPhotoWidth = fitWidth
        LayoutPhotos()
    End Sub

    Private Function PixelsPerSourcePixel(diagramScale As Single) As Single
        If sumarm <= 0 OrElse diagramScale <= 0 OrElse current_scale <= 0 Then Return 1
        Return diagramScale * current_scale / sumarm
    End Function

    Private Sub MatchDiagramScale()
        requestedPhotoScale = PixelsPerSourcePixel(DiagramZoom(PictureBox1.Height))
        fitPhotoWidth = False
        LayoutPhotos()
    End Sub

    Private Sub AttachAnalysisWheelFilter(attach As Boolean)
        If attach = analysisWheelFilterAttached Then Return
        analysisWheelFilterAttached = attach
        If attach Then
            Application.AddMessageFilter(Me)
        Else
            Application.RemoveMessageFilter(Me)
        End If
    End Sub

    Private Function FilterAnalysisWheel(ByRef message As Message) As Boolean Implements IMessageFilter.PreFilterMessage
        Const MouseWheel As Integer = &H20A
        Const MouseHorizontalWheel As Integer = &H20E
        If message.Msg <> MouseWheel AndAlso message.Msg <> MouseHorizontalWheel Then Return False
        If Control.FromChildHandle(message.HWnd)?.FindForm() IsNot Me Then Return False

        Dim coordinates = message.LParam.ToInt64()
        Dim pointerOnScreen As New Point(WheelSignedWord(coordinates), WheelSignedWord(coordinates >> 16))
        Dim wheel = message.WParam.ToInt64()
        Dim steps = WheelSignedWord(wheel >> 16) / 120.0
        Dim zooming = message.Msg = MouseWheel AndAlso (wheel And &H8L) <> 0
        If zooming AndAlso Not SplitContainer1.Panel1Collapsed AndAlso Not diagrams.Panel1Collapsed AndAlso
           PictureBox1.ClientRectangle.Contains(PictureBox1.PointToClient(pointerOnScreen)) AndAlso
           diagrams.Panel1.ClientRectangle.Contains(diagrams.Panel1.PointToClient(pointerOnScreen)) Then
            ZoomDiagram(steps)
            Return True
        End If

        Dim pointer = photos.PointToClient(pointerOnScreen)
        If Not photos.Visible OrElse Not photos.ClientRectangle.Contains(pointer) Then Return False
        If zooming Then
            If photoDrag = 0 Then ZoomPhotos(pointer, steps)
        Else
            Const MkShift As Long = &H4L
            If message.Msg = MouseWheel AndAlso (wheel And MkShift) = 0 AndAlso photoVerticalScroll.Enabled Then
                ScrollPhotosVertically(photoVerticalScroll.Value - CInt(steps * photoVerticalScroll.SmallChange))
            Else
                Dim direction = If(message.Msg = MouseHorizontalWheel, 1, -1)
                ScrollPhotos(photoScroll.Value + CInt(steps * direction * MinimumPhotoCellWidth * 2))
            End If
        End If
        Return True
    End Function

    Private Shared Function WheelSignedWord(value As Long) As Integer
        Dim word = CInt(value And &HFFFFL)
        Return If(word >= &H8000, word - &H10000, word)
    End Function

    Private Sub ScrollPhotos(x As Integer)
        photoScroll.Value = Math.Clamp(x, 0, Math.Max(0, photoContentWidth - photos.ClientSize.Width))
    End Sub

    Private Sub ScrollPhotosVertically(y As Integer)
        photoVerticalScroll.Value = Math.Clamp(y, 0, Math.Max(0, photoContentHeight - photos.ClientSize.Height))
    End Sub

    Private Sub ZoomPhotos(pointer As Point, steps As Double)
        If photoScale <= 0 OrElse steps = 0 Then Return
        Dim contentX = pointer.X + photoScroll.Value
        Dim contentY = pointer.Y + photoVerticalScroll.Value
        Dim anchor = PhotoPosition(pointer)
        Dim fractionX = contentX / Math.Max(1, photoContentWidth)
        Dim fractionY = contentY / Math.Max(1, photoContentHeight)
        If anchor > 0 Then
            Dim cell = PhotoCell(anchor)
            fractionX = (contentX - cell.Left) / cell.Width
            fractionY = (contentY - cell.Top) / cell.Height
        End If
        requestedPhotoScale = CSng(Math.Clamp(photoScale * Math.Pow(1.2, steps), Math.Min(0.01F, photoScale), 1000))
        fitPhotoWidth = False
        LayoutPhotos()
        Dim newX = fractionX * photoContentWidth
        Dim newY = fractionY * photoContentHeight
        If anchor > 0 Then
            Dim cell = PhotoCell(anchor)
            newX = cell.Left + fractionX * cell.Width
            newY = cell.Top + fractionY * cell.Height
        End If
        ScrollPhotos(CInt(newX) - pointer.X)
        ScrollPhotosVertically(CInt(newY) - pointer.Y)
    End Sub

    Private Function PhotoBounds(position As Integer, axis As Single, rowTop As Single, rowBottom As Single) As RectangleF
        Dim cell = PhotoCell(position)
        Dim center = cell.Left + cell.Width / 2.0F
        Dim id = Range(position)
        Dim photo As Bitmap = Nothing
        If Not cutouts.TryGetValue(id, photo) Then
            Dim top = Math.Clamp(axis - Font.Height / 2.0F, rowTop, rowBottom - Font.Height)
            Return New RectangleF(cell.Left, top, cell.Width, Font.Height)
        End If
        Dim width = photo.Width * photoScale
        Return New RectangleF(center - width / 2.0F, axis - centromeres(id) * photoScale, width, photo.Height * photoScale)
    End Function

    Private Sub PaintPhotos(g As Graphics, interactive As Boolean)
        g.Clear(Color.White)
        If interactive Then g.TranslateTransform(-photoScroll.Value, -photoVerticalScroll.Value)
        Dim visible = g.VisibleClipBounds
        Dim ploidy = Math.Max(1, times)
        Dim scaledHeight = (upperExtent + lowerExtent) * photoScale
        Dim rowHeight = Math.Max(scaledHeight, Font.Height)
        Dim rowInset = (photoImageHeight - rowHeight) / 2.0F
        g.InterpolationMode = InterpolationMode.HighQualityBicubic
        Using center As New StringFormat With {.Alignment = StringAlignment.Center, .LineAlignment = StringAlignment.Center}
            For pos = 1 To photoCells.Length
                Dim cell = PhotoCell(pos)
                Dim rowTop = cell.Top + rowInset
                Dim rowBottom = rowTop + rowHeight
                Dim axis = rowTop + (rowHeight - scaledHeight) / 2.0F + upperExtent * photoScale
                Dim labelTop = rowBottom + PhotoLabelGap
                Dim ruleY = labelTop + photoLabelHeight
                If (pos - 1) Mod ploidy = 0 Then
                    Dim lastPosition = Math.Min(pos + ploidy - 1, photoCells.Length)
                    Dim last = PhotoCell(lastPosition)
                    Dim groupBounds As New Rectangle(cell.Left, cell.Top, last.Right - cell.Left, cell.Height)
                    If visible.IntersectsWith(groupBounds) Then
                        g.DrawLine(Pens.Gray, cell.Left + 4, ruleY, last.Right - 4, ruleY)
                        g.DrawString(((pos - 1) \ ploidy + 1).ToString(), Font, Brushes.Black,
                                     New RectangleF(cell.Left, ruleY + 1, groupBounds.Width, photoLabelHeight - 1), center)
                    End If
                End If
                If Not visible.IntersectsWith(cell) Then Continue For

                Dim bounds = PhotoBounds(pos, axis, rowTop, rowBottom)
                Dim id = Range(pos)
                Dim bmp As Bitmap = Nothing
                If cutouts.TryGetValue(id, bmp) Then
                    If grayPhotos.Checked Then
                        Dim gray As Bitmap = Nothing
                        If Not grayCutouts.TryGetValue(id, gray) Then
                            gray = Form_meansure.CreateGrayscaleBitmap(bmp)
                            grayCutouts.Add(id, gray)
                        End If
                        bmp = gray
                    End If
                    g.DrawImage(bmp, bounds)
                Else
                    g.DrawString("?", Font, Brushes.Gray, bounds, center)
                End If
                g.DrawString(id.ToString(), Font, Brushes.Black,
                             New RectangleF(cell.Left, labelTop, cell.Width, photoLabelHeight - 1), center)
                If interactive AndAlso (pos = photoDrag OrElse pos = photoDrop) Then
                    Dim outlineTop = rowTop - 2
                    g.DrawRectangle(Pens.Red, cell.X, outlineTop, cell.Width - 1, labelTop + photoLabelHeight - outlineTop)
                End If
            Next
        End Using
    End Sub

    Private Sub ExportPhotos(sender As Object, e As EventArgs)
        LayoutPhotoRow()
        SaveAnalysisPng("karyogram.png", New Size(photoContentWidth, photoContentHeight),
                        Sub(canvas) PaintPhotos(canvas, False))
    End Sub
End Class

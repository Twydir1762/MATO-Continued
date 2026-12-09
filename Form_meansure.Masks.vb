Imports System.Drawing.Drawing2D

Partial Public Class Form_meansure
    Private hoveredChromosome As Integer
    Private maskTarget As my_points
    Private workingMask As Region
    Private ReadOnly contour As New List(Of PointF)
    Private eraseStroke As Boolean
    Private strokeButton As MouseButtons
    Private pointer As PointF?
    Private Shared Function MaskIcon(brush As Boolean) As Bitmap
        Dim icon As New Bitmap(48, 48)
        Using g = Graphics.FromImage(icon), blue As New Pen(Color.FromArgb(68, 114, 196), 3.5F),
              green As New SolidBrush(Color.FromArgb(112, 173, 71)), orange As New SolidBrush(Color.FromArgb(237, 125, 49))
            g.SmoothingMode = SmoothingMode.AntiAlias
            blue.StartCap = LineCap.Round
            blue.EndCap = LineCap.Round
            If brush Then
                Using handle As New Pen(blue.Color, 7) With {.EndCap = LineCap.Round}
                    g.DrawLine(handle, 19, 28, 39, 7)
                End Using
                g.FillPolygon(orange, {New Point(14, 26), New Point(21, 21), New Point(26, 26), New Point(20, 33)})
                Using tip As New GraphicsPath()
                    tip.AddBezier(19, 30, 8, 24, 12, 38, 4, 39)
                    tip.AddBezier(4, 39, 14, 43, 26, 38, 19, 30)
                    g.FillPath(green, tip)
                End Using
            Else
                g.TranslateTransform(23, 20)
                g.RotateTransform(-23)
                g.FillEllipse(green, -17, -11, 34, 22)
                g.DrawEllipse(blue, -17, -11, 34, 22)
                g.ResetTransform()
                g.DrawBezier(blue, 16, 29, 6, 43, 34, 43, 29, 32)
                g.FillEllipse(orange, 12, 26, 8, 8)
            End If
        End Using
        Return icon
    End Function

    Private Sub CancelMaskStroke()
        If workingMask Is Nothing Then Return
        workingMask.Dispose()
        workingMask = Nothing
        maskTarget = Nothing
        contour.Clear()
        Picture.Capture = False
        Picture.InvalidatePreview()
    End Sub

    Private Function MaskPoint(e As MouseEventArgs) As PointF
        Return New PointF(e.X / zoom_radio, e.Y / zoom_radio)
    End Function

    Private Sub BeginMaskStroke(e As MouseEventArgs)
        If e.Button <> MouseButtons.Left AndAlso e.Button <> MouseButtons.Right Then Return
        If workingMask IsNot Nothing OrElse Picture.Image Is Nothing Then Return
        If selectionMode = SelectionTool.Cursor Then
            If e.Button <> MouseButtons.Left Then Return
            Dim hit = ChromosomeUnderCursor(e.Location)
            If hit > 0 Then
                ListView1.Items(hit - 1).Selected = True
                ListView1.Items(hit - 1).EnsureVisible()
            End If
            Return
        End If
        Dim id = If(ListView1.SelectedIndices.Count > 0, ListView1.SelectedIndices(0) + 1, 0)
        If id = 0 Then
            UpdateMaskHint()
            System.Media.SystemSounds.Beep.Play()
            Return
        End If
        maskTarget = DirectCast(points_group(id), my_points)
        workingMask = maskTarget.CreateFineMaskRegion()
        strokeButton = e.Button
        eraseStroke = e.Button = MouseButtons.Right
        Picture.Capture = True
        ExtendMaskStroke(e)
    End Sub

    Private Sub ExtendMaskStroke(e As MouseEventArgs)
        Dim previousHover = hoveredChromosome
        hoveredChromosome = 0
        Dim overImage = Picture.ImageRectangle.Contains(e.Location)
        If selectionMode = SelectionTool.Cursor AndAlso e.Button = MouseButtons.None AndAlso overImage Then
            hoveredChromosome = ChromosomeUnderCursor(e.Location)
        End If
        Dim p = MaskPoint(e)
        Dim previousPointer = pointer
        pointer = If(overImage, CType(p, PointF?), Nothing)
        If workingMask IsNot Nothing AndAlso (contour.Count = 0 OrElse contour.Last() <> p) Then
            If brushMode Then
                Using path As New GraphicsPath(FillMode.Winding)
                    Dim radius As Single = Diameter / 2.0F
                    path.AddEllipse(p.X - radius, p.Y - radius, Diameter, Diameter)
                    If contour.Count > 0 Then
                        Using segment As New GraphicsPath(), pen As New Pen(Color.Black, Diameter)
                            segment.AddLine(contour.Last(), p)
                            segment.Widen(pen)
                            Using stamp = FineRegion(segment), cap = FineRegion(path)
                                stamp.Union(cap)
                                ApplyMask(stamp)
                            End Using
                        End Using
                    Else
                        Using stamp = FineRegion(path)
                            ApplyMask(stamp)
                        End Using
                    End If
                End Using
            End If
            contour.Add(p)
            Picture.InvalidatePreview()
        ElseIf hoveredChromosome <> previousHover OrElse
               (brushMode AndAlso ListView1.SelectedIndices.Count > 0 AndAlso Not Nullable.Equals(previousPointer, pointer)) Then
            Picture.InvalidatePreview()
        End If
    End Sub

    Private Shared Function FineRegion(path As GraphicsPath) As Region
        Using scale As New Matrix()
            scale.Scale(my_points.MaskResolution, my_points.MaskResolution)
            path.Transform(scale)
        End Using
        Return New Region(path)
    End Function

    Private Sub ApplyMask(area As Region)
        If eraseStroke Then
            workingMask.Exclude(area)
        Else
            workingMask.Union(area)
        End If
    End Sub

    Private Sub FinishMaskStroke(e As MouseEventArgs)
        If workingMask Is Nothing OrElse e.Button <> strokeButton Then Return
        ExtendMaskStroke(e)
        CommitMaskStroke()
    End Sub

    Private Sub CommitMaskStroke()
        If workingMask Is Nothing Then Return
        If Not brushMode AndAlso contour.Count >= 3 Then
            Using path As New GraphicsPath()
                path.AddPolygon(contour.ToArray())
                Using area = FineRegion(path)
                    ApplyMask(area)
                End Using
            End Using
        End If
        workingMask.Intersect(New RectangleF(0, 0, CSng(Picture.Image.Width) * my_points.MaskResolution, CSng(Picture.Image.Height) * my_points.MaskResolution))
        Using identity As New Matrix()
            maskTarget.MaskRects = workingMask.GetRegionScans(identity).Select(Function(r) Rectangle.Round(r)).ToArray()
        End Using
        CancelMaskStroke()
    End Sub

    Private Sub DrawMasks(g As Graphics)
        If Not maskMode Then Return
        Dim state = g.Save()
        Try
            g.SmoothingMode = SmoothingMode.AntiAlias
            g.ScaleTransform(zoom_radio, zoom_radio)
            Using selected As New SolidBrush(Color.FromArgb(125, activeMaskColor)),
                  hovered As New SolidBrush(Color.FromArgb(110, hoverColor)),
                  other As New SolidBrush(Color.FromArgb(100, Color.Black)),
                  pen As New Pen(If(workingMask IsNot Nothing AndAlso eraseStroke, Color.OrangeRed, activeMaskColor), 1.5F / zoom_radio)
                For i = 1 To ListView1.Items.Count
                    Dim group = DirectCast(points_group(i), my_points)
                    Dim colorBrush = If(i = hoveredChromosome AndAlso Not bPictureBoxDragging, hovered, If(ListView1.Items(i - 1).Selected, selected, other))
                    If group IsNot maskTarget AndAlso group.MaskRects.Length = 0 Then Continue For
                    Dim saved = g.Save()
                    ' Adjacent scan rectangles share edges and must cover each screen pixel once.
                    g.SmoothingMode = SmoothingMode.None
                    g.ScaleTransform(1.0F / my_points.MaskResolution, 1.0F / my_points.MaskResolution)
                    If group Is maskTarget Then
                        g.FillRegion(colorBrush, workingMask)
                    ElseIf group.MaskRects.Length > 0 Then
                        g.FillRectangles(colorBrush, group.MaskRects)
                    End If
                    g.Restore(saved)
                Next
                If brushMode AndAlso pointer.HasValue AndAlso ListView1.SelectedIndices.Count > 0 Then
                    Dim radius As Single = Diameter / 2.0F
                    g.DrawEllipse(pen, pointer.Value.X - radius, pointer.Value.Y - radius, Diameter, Diameter)
                ElseIf contour.Count > 1 Then
                    g.DrawLines(pen, contour.ToArray())
                    g.DrawLine(pen, contour.Last(), contour(0))
                End If
            End Using
        Finally
            g.Restore(state)
        End Try
        If HideTracing Then
            DrawChromosomeNumbers(g)
        Else
            DrawHoveredChromosome(g)
        End If
    End Sub

    Private Sub DrawHoveredChromosome(g As Graphics)
        If selectionMode <> SelectionTool.Cursor OrElse hoveredChromosome <= 0 OrElse
           hoveredChromosome > ListView1.Items.Count OrElse bPictureBoxDragging Then Return
        Dim group = DirectCast(points_group(hoveredChromosome), my_points)
        Using highlight As New Pen(hoverColor, 3.0F) With {.StartCap = LineCap.Round, .EndCap = LineCap.Round, .LineJoin = LineJoin.Round}
            For arm = 1 To 2
                If Not IsEditableArm(group, arm) Then Continue For
                Dim points = ArmPoints(group, arm)
                Dim vertices(ArmCount(group, arm)) As PointF
                For i = 0 To vertices.Length - 1
                    vertices(i) = New PointF(points(i).X * zoom_radio, points(i).Y * zoom_radio)
                Next
                g.DrawLines(highlight, vertices)
            Next
        End Using
    End Sub
    Private Function ChromosomeUnderCursor(position As Point) As Integer
        If Not HideTracing Then
            Dim hit = NearestArmSegment(position).Id
            If hit > 0 Then Return hit
        End If

        Dim maskPoint As New Point(CInt(position.X / zoom_radio * my_points.MaskResolution),
                                  CInt(position.Y / zoom_radio * my_points.MaskResolution))
        Dim maskHit As Integer = 0
        Dim labelHit As Integer = 0
        Dim closest As Double = 18 * 18
        For id = 1 To ListView1.Items.Count
            Dim group = DirectCast(points_group(id), my_points)
            If group.MaskRects.Any(Function(rect) rect.Contains(maskPoint)) Then maskHit = id
            If Not HideTracing Then Continue For
            Dim label = ChromosomeLabelPosition(group)
            If Not label.HasValue Then Continue For
            Dim distance = (position.X - label.Value.X) ^ 2 + (position.Y - label.Value.Y) ^ 2
            If distance >= closest Then Continue For
            closest = distance
            labelHit = id
        Next
        Return If(labelHit > 0, labelHit, maskHit)
    End Function

    Private Function ChromosomeLabelPosition(group As my_points) As PointF?
        Dim first = IsEditableArm(group, 1)
        Dim second = IsEditableArm(group, 2)
        If first OrElse second Then
            Dim arm = If(first AndAlso (Not second OrElse CDbl(group.points_value_1) >= group.points_value_2), 1, 2)
            Dim points = ArmPoints(group, arm)
            Dim count = ArmCount(group, arm)
            Dim remaining = PolylineLength(points, count) / 2
            For i = 1 To count
                Dim dx = CDbl(points(i).X) - points(i - 1).X
                Dim dy = CDbl(points(i).Y) - points(i - 1).Y
                Dim length = Math.Sqrt(dx * dx + dy * dy)
                If length > 0 AndAlso remaining <= length Then
                    Dim ratio = remaining / length
                    Return New PointF(CSng((points(i - 1).X + ratio * dx) * zoom_radio),
                                      CSng((points(i - 1).Y + ratio * dy) * zoom_radio))
                End If
                remaining -= length
            Next
            Return New PointF(points(0).X * zoom_radio, points(0).Y * zoom_radio)
        End If
        If group.MaskRects.Length = 0 Then Return Nothing
        Dim bounds = group.MaskRects.Aggregate(Function(a, b) Rectangle.Union(a, b))
        Dim scale = zoom_radio / my_points.MaskResolution
        Return New PointF((bounds.Left + bounds.Width / 2.0F) * scale, (bounds.Top + bounds.Height / 2.0F) * scale)
    End Function

    Private Sub DrawChromosomeNumbers(g As Graphics)
        Using font As New Font("Arial", 12),
              highlight As New SolidBrush(hoverColor),
              center As New StringFormat With {.Alignment = StringAlignment.Center, .LineAlignment = StringAlignment.Center}
            For Each id In Enumerable.Range(1, ListView1.Items.Count).OrderBy(Function(index) index = hoveredChromosome)
                Dim position = ChromosomeLabelPosition(DirectCast(points_group(id), my_points))
                If Not position.HasValue Then Continue For
                Dim label = id.ToString()
                Dim size = g.MeasureString(label, font)
                Dim isHovered = selectionMode = SelectionTool.Cursor AndAlso id = hoveredChromosome AndAlso Not bPictureBoxDragging
                Dim foreground = If(isHovered AndAlso hoverColor.GetBrightness() < 0.55F, Brushes.White, Brushes.Black)
                g.FillRectangle(If(isHovered, highlight, Brushes.White),
                                position.Value.X - size.Width / 2, position.Value.Y - size.Height / 2, size.Width, size.Height)
                g.DrawString(label, font, foreground, position.Value, center)
            Next
        End Using
    End Sub
End Class

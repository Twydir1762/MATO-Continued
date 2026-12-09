Imports System.Drawing.Drawing2D

Partial Public Class Form_meansure
    Private ReadOnly editPointsButton As New ToolStripButton("Edit points") With {
        .CheckOnClick = True, .DisplayStyle = ToolStripItemDisplayStyle.Image,
        .AccessibleName = "Edit points",
        .ToolTipText = "Edit points: Enter applies and exits, Delete removes, Ctrl+Z undoes"}
    Private Const PointHitRadiusSquared As Integer = 9 * 9
    Private selectedEditGroup As my_points
    Private selectedEditArm As Integer
    Private selectedEditPoint As Integer = -1
    Private dragSnapshot As PointEditSnapshot
    Private ReadOnly pointUndo As New Stack(Of PointEditSnapshot)

    Private Class PointEditSnapshot
        Public Group As my_points
        Public Arm As Integer
        Public Points As Point()
        Public Count As Integer
        Public Value As Single
        Public HistoryPoint As Point
        Public Scale As Double
    End Class

    Private ReadOnly Property EditingPoints As Boolean
        Get
            Return editPointsButton.Checked
        End Get
    End Property

    Private ReadOnly Property EditList As ListView
        Get
            Return If(mode_type = 0, ListView2, ListView1)
        End Get
    End Property

    Private Sub InitializePointEditing(sender As Object, e As EventArgs) Handles MyBase.Load
        Dim resources As New System.ComponentModel.ComponentResourceManager(GetType(Form_meansure))
        editPointsButton.Image = DirectCast(resources.GetObject("EditPoints.Image"), Image)
        ToolStrip1.Items.Insert(ToolStrip1.Items.IndexOf(TS_Size) + 1, editPointsButton)
        InitializeMaskTools()
        AddHandler editPointsButton.CheckedChanged, AddressOf TogglePointEditing
        AddHandler ListView1.SelectedIndexChanged, AddressOf EditSelectionChanged
        AddHandler ListView2.SelectedIndexChanged, AddressOf EditSelectionChanged
        AddHandler Picture.MouseCaptureChanged, AddressOf EditCaptureChanged
    End Sub

    Private Sub TogglePointEditing(sender As Object, e As EventArgs)
        CancelPointDrag()
        selectedEditGroup = Nothing
        selectedEditPoint = -1
        pointUndo.Clear()
        If editPointsButton.Checked Then
            EndMask()
            StopWheelZoom()
            bPictureBoxDragging = False
            in_meansure = False
            operate = "null"
            has_record = True
            TS_Lines.Checked = False
            TS_Size.Checked = False
            ToolStripStatusLabel1.Text = "Drag points or double-click a line to insert. Enter applies and exits."
        End If
        Picture.Invalidate()
    End Sub

    Private Sub EndPointEditing()
        EndMask()
        If editPointsButton.Checked Then editPointsButton.Checked = False
    End Sub

    Private Sub EditSelectionChanged(sender As Object, e As EventArgs)
        If Not EditingPoints OrElse sender IsNot EditList Then Return
        CancelPointDrag()
        selectedEditGroup = Nothing
        selectedEditPoint = -1
        Picture.InvalidatePreview()
    End Sub

    Private Function ArmPoints(group As my_points, arm As Integer) As Point()
        Return If(arm = 1, group.points_group_1, group.points_group_2)
    End Function

    Private Function ArmCount(group As my_points, arm As Integer) As Integer
        Return If(arm = 1, group.points_count_1, group.points_count_2)
    End Function

    Private Function IsEditableArm(group As my_points, arm As Integer) As Boolean
        If mode_type = 0 AndAlso arm <> 1 Then Return False
        Return If(arm = 1, group.points_type_1, group.points_type_2) = 0 AndAlso ArmCount(group, arm) >= 1
    End Function

    Private Function CapturePointEdit(id As Integer, arm As Integer) As PointEditSnapshot
        Dim group = DirectCast(points_group(id), my_points)
        Dim points = ArmPoints(group, arm)
        Dim count = ArmCount(group, arm)
        Dim value As Single = CSng(If(arm = 1, group.points_value_1, group.points_value_2))
        Dim pixels = PolylineLength(points, count)
        Return New PointEditSnapshot With {
            .Group = group, .Arm = arm, .Points = DirectCast(points.Clone(), Point()),
            .Count = count, .Value = value, .HistoryPoint = his_point(id),
            .Scale = If(pixels > 0, value / pixels, current_scale)}
    End Function

    Private Function PolylineLength(points As Point(), count As Integer) As Double
        Dim length As Double = 0
        For i = 1 To count
            Dim dx As Double = points(i).X - points(i - 1).X
            Dim dy As Double = points(i).Y - points(i - 1).Y
            length += Math.Sqrt(dx * dx + dy * dy)
        Next
        Return length
    End Function

    Private Function FindEditPoint(position As Point) As (Id As Integer, Arm As Integer, Index As Integer)
        Dim nearest As Double = PointHitRadiusSquared
        Dim hit As (Id As Integer, Arm As Integer, Index As Integer)
        For id = 1 To Math.Min(data_count, EditList.Items.Count)
            Dim group = TryCast(points_group(id), my_points)
            If group Is Nothing Then Continue For
            For arm = 1 To 2
                If Not IsEditableArm(group, arm) Then Continue For
                Dim points = ArmPoints(group, arm)
                For i = 0 To ArmCount(group, arm)
                    Dim dx = position.X - points(i).X * CDbl(zoom_radio)
                    Dim dy = position.Y - points(i).Y * CDbl(zoom_radio)
                    Dim distance = dx * dx + dy * dy
                    If distance > nearest OrElse (distance = nearest AndAlso hit.Id <> 0) Then Continue For
                    nearest = distance
                    hit = (id, arm, i)
                Next
            Next
        Next
        Return hit
    End Function

    Private Function EditPointsMouseDown(e As MouseEventArgs) As Boolean
        If Not EditingPoints OrElse e.Button = MouseButtons.Middle Then Return False
        If e.Button <> MouseButtons.Left Then Return True
        Dim hit = FindEditPoint(e.Location)
        If hit.Id = 0 Then
            selectedEditGroup = Nothing
            selectedEditPoint = -1
        Else
            EditList.Items(hit.Id - 1).Selected = True
            selectedEditGroup = DirectCast(points_group(hit.Id), my_points)
            selectedEditArm = hit.Arm
            selectedEditPoint = hit.Index
            If e.Clicks = 1 Then
                StopWheelZoom()
                dragSnapshot = CapturePointEdit(hit.Id, hit.Arm)
                Picture.Capture = True
            End If
        End If
        Picture.InvalidatePreview()
        Return True
    End Function

    Private Function EditPointsMouseMove(e As MouseEventArgs) As Boolean
        If Not EditingPoints OrElse bPictureBoxDragging Then Return False
        If dragSnapshot IsNot Nothing Then
            Dim maxX = Math.Max(0, CInt(Picture.ImageWidth / zoom_radio) - 1)
            Dim maxY = Math.Max(0, CInt(Picture.ImageHeight / zoom_radio) - 1)
            ArmPoints(dragSnapshot.Group, dragSnapshot.Arm)(selectedEditPoint) =
                New Point(Math.Clamp(CInt(e.X / zoom_radio), 0, maxX),
                          Math.Clamp(CInt(e.Y / zoom_radio), 0, maxY))
            Picture.Invalidate()
        End If
        Return True
    End Function

    Private Function EditPointsMouseUp(e As MouseEventArgs) As Boolean
        If Not EditingPoints OrElse e.Button = MouseButtons.Middle Then Return False
        FinishPointDrag()
        Return True
    End Function

    Private Sub FinishPointDrag()
        If dragSnapshot Is Nothing Then Return
        Dim snapshot = dragSnapshot
        dragSnapshot = Nothing
        Picture.Capture = False
        If ArmPoints(snapshot.Group, snapshot.Arm)(selectedEditPoint) <> snapshot.Points(selectedEditPoint) Then
            CommitPointEdit(snapshot)
        End If
    End Sub

    Private Sub EditCaptureChanged(sender As Object, e As EventArgs)
        If Not Picture.Capture Then CancelPointDrag()
    End Sub

    Private Sub CancelPointDrag()
        If dragSnapshot Is Nothing Then Return
        Dim snapshot = dragSnapshot
        dragSnapshot = Nothing
        Array.Copy(snapshot.Points, ArmPoints(snapshot.Group, snapshot.Arm), snapshot.Points.Length)
        Picture.Capture = False
        Picture.Invalidate()
    End Sub

    Private Function NearestArmSegment(position As Point, Optional inserting As Boolean = False) As (Id As Integer, Arm As Integer, Index As Integer, Location As Point)
        Dim bestDistance As Double = PointHitRadiusSquared
        Dim id As Integer = 0
        Dim insertAt As Integer
        Dim insertArm As Integer
        Dim inserted As Point
        For candidate = 1 To Math.Min(data_count, EditList.Items.Count)
            Dim candidateGroup = TryCast(points_group(candidate), my_points)
            If candidateGroup Is Nothing Then Continue For
            For arm = 1 To 2
                If Not IsEditableArm(candidateGroup, arm) Then Continue For
                Dim points = ArmPoints(candidateGroup, arm)
                Dim count = ArmCount(candidateGroup, arm)
                If inserting AndAlso count >= points.Length - 1 Then Continue For
                For i = 0 To count - 1
                    Dim ax = points(i).X * CDbl(zoom_radio)
                    Dim ay = points(i).Y * CDbl(zoom_radio)
                    Dim dx = (points(i + 1).X - points(i).X) * CDbl(zoom_radio)
                    Dim dy = (points(i + 1).Y - points(i).Y) * CDbl(zoom_radio)
                    Dim squaredLength = dx * dx + dy * dy
                    If squaredLength = 0 Then Continue For
                    Dim fraction = Math.Clamp(((position.X - ax) * dx + (position.Y - ay) * dy) / squaredLength, 0.0, 1.0)
                    Dim x = ax + fraction * dx
                    Dim y = ay + fraction * dy
                    Dim distance = (position.X - x) ^ 2 + (position.Y - y) ^ 2
                    If distance < bestDistance OrElse (distance = bestDistance AndAlso id = 0) Then
                        bestDistance = distance
                        id = candidate
                        insertAt = i + 1
                        insertArm = arm
                        inserted = New Point(CInt(x / zoom_radio), CInt(y / zoom_radio))
                    End If
                Next
            Next
        Next
        Return (id, insertArm, insertAt, inserted)
    End Function

    Private Sub InsertEditablePoint(e As MouseEventArgs)
        If e.Button <> MouseButtons.Left Then Return
        CancelPointDrag()
        If FindEditPoint(e.Location).Id <> 0 Then Return
        Dim hit = NearestArmSegment(e.Location, inserting:=True)
        Dim id = hit.Id
        Dim insertArm = hit.Arm
        Dim insertAt = hit.Index
        Dim inserted = hit.Location
        If id = 0 Then Return
        EditList.Items(id - 1).Selected = True
        Dim group = DirectCast(points_group(id), my_points)
        Dim snapshot = CapturePointEdit(id, insertArm)
        Dim target = ArmPoints(group, insertArm)
        Array.Copy(target, insertAt, target, insertAt + 1, snapshot.Count - insertAt + 1)
        target(insertAt) = inserted
        SetArmCount(group, insertArm, snapshot.Count + 1)
        selectedEditGroup = group
        selectedEditArm = insertArm
        selectedEditPoint = insertAt
        CommitPointEdit(snapshot)
    End Sub

    Private Sub SetArmCount(group As my_points, arm As Integer, count As Integer)
        If arm = 1 Then
            group.points_count_1 = count
        Else
            group.points_count_2 = count
        End If
    End Sub

    Protected Overrides Function ProcessCmdKey(ByRef message As Message, keyData As Keys) As Boolean
        If maskMode Then
            If Not diameterInput.ContainsFocus Then
                Select Case keyData
                    Case Keys.D1, Keys.NumPad1
                        SetSelectionTool(SelectionTool.Cursor)
                        Return True
                    Case Keys.D2, Keys.NumPad2
                        SetSelectionTool(SelectionTool.Lasso)
                        Return True
                    Case Keys.D3, Keys.NumPad3
                        SetSelectionTool(SelectionTool.Brush)
                        Return True
                End Select
            End If
            If keyData = Keys.Enter AndAlso selectionMode <> SelectionTool.Cursor Then
                ApplySelectionEdits()
                Return True
            End If
            If keyData = Keys.Escape Then
                If selectionMode = SelectionTool.Cursor Then
                    EndMask()
                Else
                    SetSelectionTool(SelectionTool.Cursor)
                End If
                Return True
            End If
        End If
        If EditingPoints Then
            Select Case keyData
                Case Keys.Enter
                    FinishPointDrag()
                    EndPointEditing()
                    ToolStripStatusLabel1.Text = "Point edits applied"
                    Return True
                Case Keys.Escape
                    CancelPointDrag()
                    Return True
                Case Keys.Delete
                    DeleteEditablePoint()
                    Return True
                Case Keys.Control Or Keys.Z
                    CancelPointDrag()
                    If pointUndo.Count > 0 Then RestorePointEdit(pointUndo.Pop())
                    Return True
            End Select
        End If
        Return MyBase.ProcessCmdKey(message, keyData)
    End Function

    Private Sub DeleteEditablePoint()
        CancelPointDrag()
        If selectedEditGroup Is Nothing OrElse selectedEditPoint < 0 Then Return
        Dim group = selectedEditGroup
        Dim id = FindGroupId(group)
        If id = 0 OrElse Not IsEditableArm(group, selectedEditArm) Then Return
        Dim count = ArmCount(group, selectedEditArm)
        If selectedEditPoint > count Then Return
        Dim snapshot = CapturePointEdit(id, selectedEditArm)
        Dim target = ArmPoints(group, selectedEditArm)
        If count = 1 Then
            Array.Clear(target, 0, count + 1)
            SetArmCount(group, selectedEditArm, 0)
            ToolStripStatusLabel1.Text = If(mode_type = 0, "Line removed. Ctrl+Z restores it.", "Arm removed. Ctrl+Z restores it.")
        Else
            Array.Copy(target, selectedEditPoint + 1, target, selectedEditPoint, count - selectedEditPoint)
            SetArmCount(group, selectedEditArm, count - 1)
        End If
        selectedEditPoint = -1
        CommitPointEdit(snapshot)
    End Sub

    Private Function FindGroupId(group As my_points) As Integer
        For id = 1 To Math.Min(data_count, EditList.Items.Count)
            If points_group(id) Is group Then Return id
        Next
        Return 0
    End Function

    Private Sub CommitPointEdit(snapshot As PointEditSnapshot)
        Dim id = FindGroupId(snapshot.Group)
        If id = 0 Then Return
        Dim group = snapshot.Group
        Dim value = CSng(PolylineLength(ArmPoints(group, snapshot.Arm), ArmCount(group, snapshot.Arm)) * snapshot.Scale)
        If snapshot.Arm = 1 Then
            group.points_value_1 = value
        Else
            group.points_value_2 = value
        End If
        Dim count = ArmCount(group, snapshot.Arm)
        If count = 0 Then
            Dim otherArm = 3 - snapshot.Arm
            Dim otherCount = ArmCount(group, otherArm)
            his_point(id) = If(otherCount > 0, ArmPoints(group, otherArm)(otherCount), Point.Empty)
        ElseIf his_point(id) = snapshot.Points(snapshot.Count) Then
            his_point(id) = ArmPoints(group, snapshot.Arm)(count)
        End If
        pointUndo.Push(snapshot)
        UpdateEditedResults(id)
    End Sub

    Private Sub RestorePointEdit(snapshot As PointEditSnapshot)
        Dim id = FindGroupId(snapshot.Group)
        If id = 0 Then Return
        EditList.Items(id - 1).Selected = True
        Array.Copy(snapshot.Points, ArmPoints(snapshot.Group, snapshot.Arm), snapshot.Points.Length)
        SetArmCount(snapshot.Group, snapshot.Arm, snapshot.Count)
        If snapshot.Arm = 1 Then
            snapshot.Group.points_value_1 = snapshot.Value
        Else
            snapshot.Group.points_value_2 = snapshot.Value
        End If
        his_point(id) = snapshot.HistoryPoint
        selectedEditPoint = -1
        UpdateEditedResults(id)
    End Sub

    Private Sub UpdateEditedResults(id As Integer)
        Dim group = DirectCast(points_group(id), my_points)
        If mode_type = 0 Then
            Dim row = ListView2.Items(id - 1)
            Dim count = If(group.points_count_1 > 0, group.points_count_1 + 1, 0)
            Dim coordinates As New System.Text.StringBuilder()
            For i As Integer = 0 To count - 1
                Dim point = group.points_group_1(i)
                coordinates.Append(point.X).Append("_"c).Append(point.Y).Append(";"c)
                line_point(i) = New Point(CInt(point.X * zoom_radio), CInt(point.Y * zoom_radio))
            Next
            node_count = count - 1
            last_count = node_count
            last_type = 0
            row.SubItems(1).Text = CSng(group.points_value_1).ToString()
            row.SubItems(2).Text = "lines"
            row.SubItems(3).Text = count.ToString()
            row.SubItems(4).Text = coordinates.ToString()
            TextBox4.Text = row.SubItems(1).Text
            has_record = True
            Picture.Invalidate()
            Return
        End If
        Dim first = CSng(group.points_value_1)
        Dim second = group.points_value_2
        Dim hasFirst = group.points_count_1 >= 1 OrElse first > 0
        Dim hasSecond = group.points_count_2 >= 1 OrElse second > 0
        If hasFirst AndAlso hasSecond Then
            longarm(id) = Math.Max(first, second)
            shortarm(id) = Math.Min(first, second)
        Else
            longarm(id) = If(hasFirst, first, -1F)
            shortarm(id) = If(hasSecond, second, -1F)
        End If
        ListView1.Items(id - 1).SubItems(1).Text = If(longarm(id) >= 0, longarm(id).ToString(), "")
        ListView1.Items(id - 1).SubItems(2).Text = If(shortarm(id) >= 0, shortarm(id).ToString(), "")
        TextBox2.Text = If(hasFirst, first.ToString(), "")
        TextBox3.Text = If(hasSecond, second.ToString(), "")
        has_record = True
        Dim complete As Boolean = True
        sumarm = 0
        summod = 0
        For i = 1 To data_count
            sumarm += longarm(i) + shortarm(i)
            If shortarm(i) > 0.1 Then summod += longarm(i) / shortarm(i)
            complete = complete AndAlso longarm(i) >= 0 AndAlso shortarm(i) >= 0
        Next
        If complete AndAlso data_count - bchrom >= 2 AndAlso times > 0 _
            AndAlso (data_count - bchrom) Mod times = 0 Then
            info()
            Analysisform.Invalidate()
        Else
            Analysisform.SetReportText(String.Empty)
        End If
        Picture.Invalidate()
    End Sub

    Private Sub DrawEditablePoints(e As PaintEventArgs)
        If Not EditingPoints Then Return
        Dim visible = Rectangle.Inflate(e.ClipRectangle, 6, 6)
        Using outline As New Pen(Color.Black, 1)
            For id = 1 To Math.Min(data_count, EditList.Items.Count)
                Dim group = TryCast(points_group(id), my_points)
                If group Is Nothing Then Continue For
                For arm = 1 To 2
                    If Not IsEditableArm(group, arm) Then Continue For
                    Dim points = ArmPoints(group, arm)
                    For i = 0 To ArmCount(group, arm)
                        Dim x = points(i).X * zoom_radio
                        Dim y = points(i).Y * zoom_radio
                        If x < visible.Left OrElse x >= visible.Right OrElse y < visible.Top OrElse y >= visible.Bottom Then Continue For
                        Dim selected = group Is selectedEditGroup AndAlso arm = selectedEditArm AndAlso i = selectedEditPoint
                        e.Graphics.FillRectangle(If(selected, Brushes.Yellow, Brushes.White), x - 5, y - 5, 10, 10)
                        e.Graphics.DrawRectangle(outline, x - 5, y - 5, 10, 10)
                    Next
                Next
            Next
        End Using
    End Sub
End Class

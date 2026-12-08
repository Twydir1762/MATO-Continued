Imports System.Drawing.Drawing2D
Public Class Form_analysis


    'Dim drawBrush As New SolidBrush(System.Drawing.Color.Red)
    'Dim armPen As New System.Drawing.Pen(System.Drawing.Color.Black, 8)

    Dim draw_font As New Font("Arial", 12)
    Dim scale_pen As New Pen(Color.Black, 3)
    Dim axis_Pen As New Pen(Color.Black, 1)

    Private ReadOnly chromosomeBounds As New Dictionary(Of Integer, RectangleF)
    Private dragSource As Integer
    Private dragTarget As Integer

    Private Sub PaintKaryoType(ByVal tempgraphics As Graphics, ByVal image_width As Integer, ByVal image_height As Integer, Optional onScreen As Boolean = False)
        Dim groupLabelY = image_height - 34
        Dim axisY = (50 + groupLabelY) \ 2
        Dim shortBase = axisY - 3
        Dim longBase = axisY + 3
        Dim zoom_radio = get_zoom_radio(Math.Max(1, axisY - 60))
        '显示标尺
        tempgraphics.SmoothingMode = SmoothingMode.AntiAlias

        Dim suiPen As New Pen(Color.FromArgb(brush_circle.Color.R, brush_circle.Color.G, brush_circle.Color.B), NumericUpDown3.Value)
        Dim bPen As New Pen(Color.Gray, NumericUpDown3.Value)
        tempgraphics.FillRectangle(Brushes.White, 0, 0, image_width, image_height)
        tempgraphics.DrawLine(scale_pen, 20, 30, If(zoom_radio > 0, CInt(20 + scale_size / sumarm * zoom_radio), 20), 30)
        tempgraphics.DrawString(scale_size.ToString & scale_unit, draw_font, brush_font, 25, 10)
        '坐标线
        tempgraphics.DrawLine(axis_Pen, 0, axisY, image_width, axisY)
        tempgraphics.DrawLine(axis_Pen, 10, 0, 10, image_height - 13)


        If data_count > 1 AndAlso zoom_radio > 0 Then
            Dim nextstep As Integer = 0
            Dim typeL As Integer = 0, typeS As Integer = 0
            Dim show_sat(3) As Integer
            show_sat(1) = 0
            show_sat(2) = 0
            show_sat(3) = 0
            For i As Integer = 1 To data_count
                Dim x, yl, ys As Integer
                x = i * NumericUpDown1.Value + nextstep
                If i Mod times = 0 Then
                    nextstep = nextstep + NumericUpDown2.Value
                End If

                yl = longarm(Range(i)) / (sumarm) * zoom_radio
                ys = shortarm(Range(i)) / (sumarm) * zoom_radio

                If MenuItem2.Checked Then
                    If bchrom_list(Range(i)) = False Then
                        If i Mod times = 0 Then
                            x = x - (i - 1) * NumericUpDown1.Value + nextstep
                            typeL = CInt((yl + typeL) / times)
                            typeS = CInt((ys + typeS) / times)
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
                            tempgraphics.DrawString(Str(i / times), draw_font, brush_font, x + NumericUpDown3.Value / 2 - 4, axisY)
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
                    If i Mod times = 1 Then
                        tempgraphics.DrawLine(axis_Pen, x + 4, image_height - 13, x + (times - 1) * NumericUpDown1.Value - 4, image_height - 13)
                        tempgraphics.DrawString(Str((i - 1) / times + 1), draw_font, brush_font, CInt(x + (times - 1) * NumericUpDown1.Value / 2 - 10), groupLabelY)
                    End If
                    tempgraphics.DrawString(Str(Range(i)), draw_font, brush_font, x + NumericUpDown3.Value / 2 - 4, axisY)
                End If

            Next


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
        info()
        Me.Refresh()
    End Sub

    Private Sub Form5_Load(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles MyBase.Load
        AddHandler SplitContainer1.Panel1.ClientSizeChanged, AddressOf ResizeDiagram
        ResizeDiagram()
    End Sub

    Private Sub ResizeDiagram()
        PictureBox1.Height = Math.Max(1, SplitContainer1.Panel1.ClientSize.Height)
        PictureBox1.Invalidate()
    End Sub

    Private Sub MenuItem1_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles MenuItem1.Click
        Dim sfd As New SaveFileDialog
        sfd.Filter = "Table format File(*.xls)|*.xls;*.xls|Text Files(*.txt)|*.txt;*.TXT|ALL Files(*.*)|*.*"
        sfd.FileName = ""
        sfd.DefaultExt = ".xls"
        sfd.CheckPathExists = True
        Dim resultdialog As DialogResult = sfd.ShowDialog()
        If resultdialog = DialogResult.OK Then
            RichTextBox1.SaveFile(sfd.FileName, RichTextBoxStreamType.PlainText)
        End If

    End Sub

    Private Sub MenuItem2_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles MenuItem2.Click
        MenuItem2.Checked = MenuItem2.Checked Xor True
        Me.Refresh()
    End Sub

    Private Sub MenuItem3_Click(ByVal sender As Object, ByVal e As EventArgs) Handles MenuItem3.Click
        Me.Refresh()
    End Sub

    Private Sub MenuItem4_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles MenuItem4.Click
        'Try
        Dim Nucbitmap As New Bitmap(PictureBox1.Width, PictureBox1.Height)
        Dim formpic As System.Drawing.Graphics = Graphics.FromImage(Nucbitmap)
        Dim sfd As New SaveFileDialog
        sfd.Filter = "PNG Files(*.png)|*.png;*.PNG|Vector file(Adobe Illustrator)|*.emf;*.EMF|ALL Files(*.*)|*.*"
        sfd.FileName = ""
        sfd.DefaultExt = ".png"
        sfd.CheckPathExists = True
        Dim resultdialog As DialogResult = sfd.ShowDialog()
        If resultdialog = DialogResult.OK Then

            If sfd.FileName.ToLower.EndsWith(".emf") Then
                Dim g As Graphics = Graphics.FromImage(Nucbitmap)
                Dim wmf As New Drawing.Imaging.Metafile(sfd.FileName, g.GetHdc())
                Dim ig As Graphics = Graphics.FromImage(wmf)
                PaintKaryoType(ig, PictureBox1.Width, PictureBox1.Height)
                ig.Dispose()
                wmf.Dispose()
                g.ReleaseHdc()
                g.Dispose()
            Else
                Dim TempGrap As Graphics = Graphics.FromImage(Nucbitmap)
                PaintKaryoType(TempGrap, PictureBox1.Width, PictureBox1.Height)
                Nucbitmap.Save(sfd.FileName)
            End If
        End If
        'Catch ex As Exception
        '    MsgBox(ex.Message)
        'End Try

    End Sub

    Private Sub Form5_VisibleChanged(ByVal sender As Object, ByVal e As EventArgs) Handles MyBase.VisibleChanged
        If Visible = True And data_count > 1 And PictureBox1.Height > 40 Then
            PictureBox1.Width = (data_count + 1) * NumericUpDown1.Value + (data_count / times + 1) * NumericUpDown2.Value + 30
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
        Using outline As New Pen(Color.Red, 2)
            For Each position In New Integer() {dragSource, dragTarget}
                Dim bounds As RectangleF
                If chromosomeBounds.TryGetValue(position, bounds) Then
                    outline.DashStyle = If(position = dragSource, DashStyle.Solid, DashStyle.Dash)
                    e.Graphics.DrawRectangle(outline, bounds.X, bounds.Y, bounds.Width, bounds.Height)
                End If
            Next
        End Using
    End Sub

    Private Function ChromosomeAt(location As Point, dropping As Boolean) As Integer
        If MenuItem2.Checked OrElse Not PictureBox1.ClientRectangle.Contains(location) Then Return 0
        Dim panelLocation = New Point(location.X + PictureBox1.Left, location.Y + PictureBox1.Top)
        If Not SplitContainer1.Panel1.ClientRectangle.Contains(panelLocation) Then Return 0
        Dim position As Integer = 0
        Dim nearest As Single = Single.MaxValue
        For Each entry In chromosomeBounds
            Dim bounds = entry.Value
            If dropping Then
                Dim center = bounds.Left + bounds.Width / 2
                Dim halfSpacing = CSng(NumericUpDown1.Value / 2)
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

    Private Sub PictureBox1_MouseDown(sender As Object, e As MouseEventArgs) Handles PictureBox1.MouseDown
        If e.Button <> MouseButtons.Left Then Return
        dragSource = ChromosomeAt(e.Location, dropping:=False)
        If dragSource = 0 Then Return
        PictureBox1.Capture = True
        PictureBox1.Cursor = Cursors.SizeAll
        PictureBox1.Invalidate()
    End Sub

    Private Sub PictureBox1_MouseMove(sender As Object, e As MouseEventArgs) Handles PictureBox1.MouseMove
        If dragSource = 0 Then
            PictureBox1.Cursor = If(ChromosomeAt(e.Location, dropping:=False) > 0, Cursors.Hand, Cursors.Default)
            Return
        End If
        Dim target = ChromosomeAt(e.Location, dropping:=True)
        If target = dragTarget Then Return
        dragTarget = target
        PictureBox1.Invalidate()
    End Sub

    Private Sub PictureBox1_MouseUp(sender As Object, e As MouseEventArgs) Handles PictureBox1.MouseUp
        If e.Button <> MouseButtons.Left OrElse dragSource = 0 Then Return
        Dim source = dragSource
        Dim destination = ChromosomeAt(e.Location, dropping:=True)
        PictureBox1.Capture = False
        If destination > 0 Then SwapChromosomes(source, destination)
    End Sub

    Private Sub PictureBox1_MouseCaptureChanged(sender As Object, e As EventArgs) Handles PictureBox1.MouseCaptureChanged
        If PictureBox1.Capture OrElse dragSource = 0 Then Return
        dragSource = 0
        dragTarget = 0
        PictureBox1.Cursor = Cursors.Default
        PictureBox1.Invalidate()
    End Sub

    Private Sub SaveResultToolStripMenuItem_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles SaveResultToolStripMenuItem.Click
        Dim sfd As New SaveFileDialog
        sfd.Filter = "Table format File(*.xls)|*.xls;*.xls|Text Files(*.txt)|*.txt;*.TXT|ALL Files(*.*)|*.*"
        sfd.FileName = ""
        sfd.DefaultExt = ".xls"
        sfd.CheckPathExists = True
        Dim resultdialog As DialogResult = sfd.ShowDialog()
        If resultdialog = DialogResult.OK Then
            RichTextBox1.SaveFile(sfd.FileName, RichTextBoxStreamType.PlainText)
        End If
    End Sub

    Private Sub SaveGraphicToolStripMenuItem_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles SaveGraphicToolStripMenuItem.Click
        MenuItem4_Click(sender, e)
    End Sub

    Private Sub IdiogramToolStripMenuItem_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles IdiogramToolStripMenuItem.Click
        IdiogramToolStripMenuItem.Checked = IdiogramToolStripMenuItem.Checked Xor True
        MenuItem2.Checked = MenuItem2.Checked Xor True
        Me.Refresh()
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

        PictureBox1.Width = (data_count + 1) * NumericUpDown1.Value + (data_count / times + 1) * NumericUpDown2.Value + 30
        PictureBox1.Refresh()
    End Sub
End Class
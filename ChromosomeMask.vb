Imports System.Drawing.Imaging
Imports System.Runtime.InteropServices

Partial Module Module_points
    Partial Class my_points
        ' Rectangles use fixed-point image coordinates so zoom does not snap outlines to source pixels.
        Public Const MaskResolution As Integer = 32
        Public MaskRects As Rectangle() = Array.Empty(Of Rectangle)()

        Public Function CreateFineMaskRegion() As Region
            Dim result As New Region()
            result.MakeEmpty()
            If MaskRects.Length > 0 Then
                Using path As New Drawing.Drawing2D.GraphicsPath(Drawing.Drawing2D.FillMode.Winding)
                    path.AddRectangles(MaskRects)
                    result.Union(path)
                End Using
            End If
            Return result
        End Function

        Public Function EncodeMask() As String
            If MaskRects.Length = 0 Then Return ""
            Return "s32:" & String.Join(";", MaskRects.Select(Function(r) $"{r.X},{r.Y},{r.Width},{r.Height}"))
        End Function

        Public Sub DecodeMask(value As String)
            If value.Length = 0 Then
                MaskRects = Array.Empty(Of Rectangle)()
                Return
            End If
            Dim factor = If(value.StartsWith("s32:", StringComparison.Ordinal), 1, MaskResolution)
            Dim offset = If(factor = 1, 4, 0)
            Dim rectangles As New List(Of Rectangle)
            While offset < value.Length
                Dim finish = value.IndexOf(";"c, offset)
                If finish < 0 Then finish = value.Length
                Dim x, y, width, height As Integer
                If ReadMaskCoordinate(value, offset, finish, x) AndAlso
                   ReadMaskCoordinate(value, offset, finish, y) AndAlso
                   ReadMaskCoordinate(value, offset, finish, width) AndAlso
                   ReadMaskCoordinate(value, offset, finish, height, lastField:=True) AndAlso
                   width > 0 AndAlso height > 0 AndAlso
                   (CLng(x) + width) * factor <= Integer.MaxValue AndAlso
                   (CLng(y) + height) * factor <= Integer.MaxValue Then
                    rectangles.Add(New Rectangle(x * factor, y * factor, width * factor, height * factor))
                End If
                offset = finish + 1
            End While
            MaskRects = rectangles.ToArray()
        End Sub

        Private Shared Function ReadMaskCoordinate(value As String, ByRef offset As Integer, finish As Integer,
                                                   ByRef result As Integer, Optional lastField As Boolean = False) As Boolean
            While offset < finish AndAlso Char.IsWhiteSpace(value(offset))
                offset += 1
            End While
            If offset < finish AndAlso value(offset) = "+"c Then offset += 1
            Dim start = offset
            Dim number As Integer = 0
            While offset < finish
                Dim digit = AscW(value(offset)) - AscW("0"c)
                If digit < 0 OrElse digit > 9 Then Exit While
                If number > (Integer.MaxValue - digit) \ 10 Then Return False
                number = number * 10 + digit
                offset += 1
            End While
            If start = offset Then Return False
            While offset < finish AndAlso Char.IsWhiteSpace(value(offset))
                offset += 1
            End While
            If lastField Then
                If offset <> finish Then Return False
            Else
                If offset = finish OrElse value(offset) <> ","c Then Return False
                offset += 1
            End If
            result = number
            Return True
        End Function

        ' The two endpoints closest to each other mark the centromere.
        Private Function UprightAngle(ByRef centromere As PointF) As Single
            If points_count_1 < 1 OrElse points_count_2 < 1 OrElse points_type_1 <> 0 OrElse points_type_2 <> 0 Then Return 0
            Dim a = {points_group_1(0), points_group_1(points_count_1)}
            Dim b = {points_group_2(0), points_group_2(points_count_2)}
            Dim nearest = Double.MaxValue
            Dim tip1, tip2 As Point
            For i = 0 To 1
                For j = 0 To 1
                    Dim distance = (CDbl(a(i).X) - b(j).X) ^ 2 + (CDbl(a(i).Y) - b(j).Y) ^ 2
                    If distance < nearest Then
                        nearest = distance
                        centromere = New PointF((CDbl(a(i).X) + b(j).X) / 2, (CDbl(a(i).Y) + b(j).Y) / 2)
                        tip1 = a(1 - i)
                        tip2 = b(1 - j)
                    End If
                Next
            Next
            Dim dx = tip2.X - tip1.X
            Dim dy = tip2.Y - tip1.Y
            If CDbl(points_value_1) < points_value_2 Then
                dx = -dx
                dy = -dy
            End If
            If dx = 0 AndAlso dy = 0 Then Return 0
            Return CSng(-90 - Math.Atan2(dy, dx) * 180 / Math.PI)
        End Function

        Public Function MaskedPhoto(photo As Image, ByRef axisY As Single) As Bitmap
            If photo Is Nothing OrElse MaskRects.Length = 0 Then Return Nothing
            Dim fineBounds = MaskRects.Aggregate(Function(a, b) Rectangle.Union(a, b))
            Dim bounds = Rectangle.Intersect(Rectangle.FromLTRB(fineBounds.Left \ MaskResolution, fineBounds.Top \ MaskResolution,
                    CInt(Math.Ceiling(fineBounds.Right / MaskResolution)), CInt(Math.Ceiling(fineBounds.Bottom / MaskResolution))),
                    New Rectangle(Point.Empty, photo.Size))
            If bounds.Width <= 0 OrElse bounds.Height <= 0 Then Return Nothing
            Using crop As New Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb)
                Using g = Graphics.FromImage(crop)
                    g.PixelOffsetMode = Drawing.Drawing2D.PixelOffsetMode.Half
                    g.DrawImage(photo, New Rectangle(Point.Empty, crop.Size), bounds, GraphicsUnit.Pixel)
                End Using
                ApplyMaskCoverage(crop, bounds)
                Dim pivot As New PointF(bounds.X + bounds.Width / 2.0F, bounds.Y + bounds.Height / 2.0F)
                Dim angle = UprightAngle(pivot)
                Dim radians = angle * Math.PI / 180
                Dim w = Math.Abs(crop.Width * Math.Cos(radians)) + Math.Abs(crop.Height * Math.Sin(radians))
                Dim h = Math.Abs(crop.Width * Math.Sin(radians)) + Math.Abs(crop.Height * Math.Cos(radians))
                Dim result As New Bitmap(CInt(Math.Ceiling(w)), CInt(Math.Ceiling(h)), PixelFormat.Format32bppPArgb)
                axisY = Math.Clamp(CSng(result.Height / 2.0 + (pivot.X - bounds.X - crop.Width / 2.0) * Math.Sin(radians) +
                                           (pivot.Y - bounds.Y - crop.Height / 2.0) * Math.Cos(radians)), 0.0F, CSng(result.Height))
                Using g = Graphics.FromImage(result)
                    g.TranslateTransform(result.Width / 2.0F, result.Height / 2.0F)
                    g.RotateTransform(angle)
                    g.DrawImage(crop, -crop.Width / 2.0F, -crop.Height / 2.0F, crop.Width, crop.Height)
                End Using
                Return result
            End Using
        End Function
        Private Sub ApplyMaskCoverage(crop As Bitmap, bounds As Rectangle)
            ' Mask scans are disjoint. Sum their coverage at source-pixel resolution for antialiased edges.
            Const fullPixel As Integer = MaskResolution * MaskResolution
            ' Store coverage changes across each row to process a wide scan in constant time.
            Dim coverage(crop.Width * crop.Height - 1) As Integer
            Dim fineBounds As New Rectangle(bounds.X * MaskResolution, bounds.Y * MaskResolution,
                                            bounds.Width * MaskResolution, bounds.Height * MaskResolution)
            For Each region In MaskRects
                Dim part = Rectangle.Intersect(region, fineBounds)
                If part.Width <= 0 OrElse part.Height <= 0 Then Continue For
                part.Offset(-fineBounds.X, -fineBounds.Y)
                Dim firstX = part.Left \ MaskResolution
                Dim lastX = (part.Right - 1) \ MaskResolution
                For y = part.Top \ MaskResolution To (part.Bottom - 1) \ MaskResolution
                    Dim top = y * MaskResolution
                    Dim height = Math.Min(part.Bottom, top + MaskResolution) - Math.Max(part.Top, top)
                    Dim offset = y * crop.Width
                    If firstX = lastX Then
                        coverage(offset + firstX) += part.Width * height
                        If firstX + 1 < crop.Width Then coverage(offset + firstX + 1) -= part.Width * height
                    Else
                        Dim firstArea = ((firstX + 1) * MaskResolution - part.Left) * height
                        Dim lastArea = (part.Right - lastX * MaskResolution) * height
                        Dim middleArea = MaskResolution * height
                        coverage(offset + firstX) += firstArea
                        coverage(offset + firstX + 1) += middleArea - firstArea
                        coverage(offset + lastX) += lastArea - middleArea
                        If lastX + 1 < crop.Width Then coverage(offset + lastX + 1) -= lastArea
                    End If
                Next
            Next

            Dim data = crop.LockBits(New Rectangle(Point.Empty, crop.Size), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb)
            Try
                Dim row(crop.Width - 1) As Integer
                For y = 0 To crop.Height - 1
                    Dim rowAddress = IntPtr.Add(data.Scan0, y * data.Stride)
                    Marshal.Copy(rowAddress, row, 0, row.Length)
                    Dim covered As Integer = 0
                    Dim offset = y * crop.Width
                    For x = 0 To row.Length - 1
                        covered += coverage(offset + x)
                        Dim pixel = row(x)
                        Dim area = Math.Min(fullPixel, covered)
                        Dim alpha = ((pixel >> 24 And &HFF) * area + fullPixel \ 2) \ fullPixel
                        row(x) = (pixel And &HFFFFFF) Or (alpha << 24)
                    Next
                    Marshal.Copy(row, 0, rowAddress, row.Length)
                Next
            Finally
                crop.UnlockBits(data)
            End Try
        End Sub
    End Class
End Module

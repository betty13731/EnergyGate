using System.ComponentModel;
using System.Drawing;
using System.Drawing.Printing;
using System.Runtime.InteropServices;

namespace Steampower.Avalonia.Services;

internal static class AvaloniaWindowsPrintService
{
    private const int ReturnDeviceContext = 0x00000100;
    private const int NoSelection = 0x00000004;
    private const int NoPageNumbers = 0x00000008;
    private const int UseDeviceModeCopiesAndCollate = 0x00040000;

    internal static async Task<bool> PrintAsync(
        string title,
        IReadOnlyList<(string Header, double Width)> columns,
        IReadOnlyList<string[]> rows)
    {
        using var document = new PrintDocument { DocumentName = title };
        document.DefaultPageSettings.Landscape = true;
        document.DefaultPageSettings.Margins = new Margins(25, 25, 25, 25);

        var a4 = document.PrinterSettings.PaperSizes
            .Cast<PaperSize>()
            .FirstOrDefault(size => size.Kind == PaperKind.A4);
        if (a4 is not null)
            document.DefaultPageSettings.PaperSize = a4;

        var dialog = new NativePrintDialog
        {
            Size = Marshal.SizeOf<NativePrintDialog>(),
            Owner = GetActiveWindow(),
            DeviceMode = document.PrinterSettings.GetHdevmode(document.DefaultPageSettings),
            DeviceNames = document.PrinterSettings.GetHdevnames(),
            Flags = ReturnDeviceContext | NoSelection | NoPageNumbers | UseDeviceModeCopiesAndCollate
        };

        try
        {
            if (!ShowPrintDialog(ref dialog))
            {
                var error = GetPrintDialogError();
                if (error != 0)
                    throw new Win32Exception((int)error);
                return false;
            }

            document.PrinterSettings.SetHdevnames(dialog.DeviceNames);
            document.PrinterSettings.SetHdevmode(dialog.DeviceMode);
            document.DefaultPageSettings.SetHdevmode(dialog.DeviceMode);
            var pagination = new PrintPagination();
            document.PrintPage += (_, args) => DrawPage(args, title, columns, rows, pagination);
            await Task.Run(document.Print);
            return true;
        }
        finally
        {
            if (dialog.DeviceContext != IntPtr.Zero)
                DeleteDC(dialog.DeviceContext);
            if (dialog.DeviceMode != IntPtr.Zero)
                GlobalFree(dialog.DeviceMode);
            if (dialog.DeviceNames != IntPtr.Zero)
                GlobalFree(dialog.DeviceNames);
        }
    }

    private static void DrawPage(
        PrintPageEventArgs args,
        string title,
        IReadOnlyList<(string Header, double Width)> columns,
        IReadOnlyList<string[]> rows,
        PrintPagination pagination)
    {
        const float titleHeight = 34;
        const float headerHeight = 30;
        const float rowHeight = 27;

        var bounds = args.MarginBounds;
        var graphics = args.Graphics;
        var totalColumnWidth = columns.Sum(column => Math.Max(1, column.Width));
        var columnWidths = columns
            .Select(column => bounds.Width * (float)(Math.Max(1, column.Width) / totalColumnWidth))
            .ToArray();

        using var titleFont = new Font("Arial", 16, FontStyle.Bold, GraphicsUnit.Point);
        using var headerFont = new Font("Arial", 8, FontStyle.Bold, GraphicsUnit.Point);
        using var rowFont = new Font("Arial", 8, FontStyle.Regular, GraphicsUnit.Point);
        using var titleBrush = new SolidBrush(Color.FromArgb(79, 79, 79));
        using var headerBrush = new SolidBrush(Color.White);
        using var rowBrush = new SolidBrush(Color.FromArgb(79, 79, 79));
        using var headerFill = new SolidBrush(Color.FromArgb(5, 116, 175));
        using var alternateFill = new SolidBrush(Color.FromArgb(243, 247, 250));
        using var borderPen = new Pen(Color.FromArgb(221, 216, 205), 0.5f);
        using var headerFormat = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap
        };
        using var rowFormat = new StringFormat
        {
            Alignment = StringAlignment.Near,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces
        };

        var x = (float)bounds.Left;
        var y = (float)bounds.Top;
        graphics.DrawString(title, titleFont, titleBrush, x, y);
        y += titleHeight;
        DrawRow(graphics, columns.Select(column => column.Header).ToArray(), columnWidths, x, y, headerHeight, headerFill, headerBrush, borderPen, headerFont, headerFormat);
        y += headerHeight;

        while (pagination.CurrentRow < rows.Count && y + rowHeight <= bounds.Bottom)
        {
            var fill = pagination.CurrentRow % 2 == 0 ? Brushes.White : alternateFill;
            DrawRow(graphics, rows[pagination.CurrentRow], columnWidths, x, y, rowHeight, fill, rowBrush, borderPen, rowFont, rowFormat);
            y += rowHeight;
            pagination.CurrentRow++;
        }

        args.HasMorePages = pagination.CurrentRow < rows.Count;
        if (!args.HasMorePages)
            pagination.CurrentRow = 0;
    }

    private static void DrawRow(
        Graphics graphics,
        IReadOnlyList<string> values,
        IReadOnlyList<float> widths,
        float left,
        float top,
        float height,
        Brush fill,
        Brush textBrush,
        Pen borderPen,
        Font font,
        StringFormat format)
    {
        for (var index = 0; index < widths.Count; index++)
        {
            var cell = new RectangleF(left, top, widths[index], height);
            graphics.FillRectangle(fill, cell);
            graphics.DrawRectangle(borderPen, cell.X, cell.Y, cell.Width, cell.Height);
            if (index < values.Count)
                graphics.DrawString(values[index] ?? string.Empty, font, textBrush, RectangleF.Inflate(cell, -4, 0), format);
            left += widths[index];
        }
    }

    private sealed class PrintPagination
    {
        public int CurrentRow { get; set; }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NativePrintDialog
    {
        public int Size;
        public IntPtr Owner;
        public IntPtr DeviceMode;
        public IntPtr DeviceNames;
        public IntPtr DeviceContext;
        public int Flags;
        public ushort FromPage;
        public ushort ToPage;
        public ushort MinimumPage;
        public ushort MaximumPage;
        public ushort Copies;
        public IntPtr Instance;
        public IntPtr CustomData;
        public IntPtr PrintHook;
        public IntPtr SetupHook;
        public IntPtr PrintTemplateName;
        public IntPtr PrintTemplate;
        public IntPtr SetupTemplateName;
        public IntPtr SetupTemplate;
    }

    [DllImport("comdlg32.dll", EntryPoint = "PrintDlgW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowPrintDialog(ref NativePrintDialog dialog);

    [DllImport("comdlg32.dll", EntryPoint = "CommDlgExtendedError")]
    private static extern uint GetPrintDialogError();

    [DllImport("user32.dll", EntryPoint = "GetActiveWindow")]
    private static extern IntPtr GetActiveWindow();

    [DllImport("gdi32.dll", EntryPoint = "DeleteDC")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteDC(IntPtr deviceContext);

    [DllImport("kernel32.dll", EntryPoint = "GlobalFree")]
    private static extern IntPtr GlobalFree(IntPtr memory);
}
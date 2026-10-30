using System.ComponentModel;
using System.Drawing;
using System.Drawing.Printing;
using System.Runtime.InteropServices;
using DotPdfium.Abstractions;
using DotPdfium.Models;

namespace Steampower.Avalonia.Services;

internal static class AvaloniaWindowsPrintService
{
    private const int ReturnDeviceContext = 0x00000100;
    private const int NoSelection = 0x00000004;
    private const int NoPageNumbers = 0x00000008;
    private const int UseDeviceModeCopiesAndCollate = 0x00040000;

    internal static async Task PrintPdfAsync(
        string title,
        IPdfDocument pdfDocument,
        int fromPage,
        int toPage,
        CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Печать PDF через системный диалог поддерживается только в Windows.");

        using var firstPage = pdfDocument.GetPage(fromPage - 1);
        using var document = new PrintDocument { DocumentName = title };
        document.DefaultPageSettings.Landscape = firstPage.WidthF > firstPage.HeightF;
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
                throw new OperationCanceledException("Пользователь отменил печать.");
            }

            document.PrinterSettings.SetHdevnames(dialog.DeviceNames);
            document.PrinterSettings.SetHdevmode(dialog.DeviceMode);
            document.DefaultPageSettings.SetHdevmode(dialog.DeviceMode);

            var pageNumber = fromPage;
            document.PrintPage += (_, args) =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var graphics = args.Graphics ?? throw new InvalidOperationException("Печатный контекст недоступен.");
                using var page = pdfDocument.GetPage(pageNumber - 1);
                var dpi = Math.Min(Math.Min(graphics.DpiX, graphics.DpiY), 300f);
                var width = Math.Max(1, (int)Math.Ceiling(page.WidthF * dpi / 72));
                var height = Math.Max(1, (int)Math.Ceiling(page.HeightF * dpi / 72));
                using var stream = page.RenderStream(
                    width,
                    height,
                    1,
                    1,
                    default,
                    PdfRenderFlags.ForPrinting | PdfRenderFlags.Annotations);
                using var image = Image.FromStream(stream);

                var bounds = args.MarginBounds;
                var scale = Math.Min(bounds.Width / (float)image.Width, bounds.Height / (float)image.Height);
                var destinationWidth = image.Width * scale;
                var destinationHeight = image.Height * scale;
                var destination = new RectangleF(
                    bounds.Left + (bounds.Width - destinationWidth) / 2,
                    bounds.Top + (bounds.Height - destinationHeight) / 2,
                    destinationWidth,
                    destinationHeight);
                graphics.DrawImage(image, destination);

                pageNumber++;
                args.HasMorePages = pageNumber <= toPage;
            };

            await Task.Run(document.Print, cancellationToken);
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
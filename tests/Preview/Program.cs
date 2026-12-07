using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

internal static class PreviewChecks
{
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (args.Length != 1) throw new ArgumentException("Pass the output directory.");
            var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            // Build the same XAML, UI code and pure geometry without AutoCAD assembly attributes.
            Assembly plugin = Assembly.GetExecutingAssembly();
            Type windowType = plugin.GetType("StairDrawer.UI.StairConfigurationWindow", true);
            Type modeType = plugin.GetType("StairDrawer.Models.StairDrawingMode", true);
            object section = Enum.Parse(modeType, "Section");
            Directory.CreateDirectory(args[0]);
            RampPreviewChecks.Run(application, args[0]);
            foreach (string shape in new[] { "StraightRadioButton", "LShapeRadioButton", "UShapeRadioButton" })
            foreach (bool reverse in new[] { false, true })
            {
                var window = (Window)Activator.CreateInstance(windowType, BindingFlags.Instance | BindingFlags.NonPublic,
                    null, new[] { section, (object)true, null }, null);
                var root = (FrameworkElement)window.Content;
                root.Measure(new Size(980, 720)); root.Arrange(new Rect(0, 0, 980, 720)); root.UpdateLayout();
                windowType.GetMethod("OnWindowLoaded", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(window, new object[] { window, new RoutedEventArgs(FrameworkElement.LoadedEvent) });
                ((RadioButton)window.FindName(shape)).IsChecked = true;
                ((CheckBox)window.FindName("DrawRailingCheckBox")).IsChecked = true;
                ((RadioButton)window.FindName("IronRailingRadioButton")).IsChecked = true;
                ((CheckBox)window.FindName("ReverseSectionViewCheckBox")).IsChecked = reverse;
                root.UpdateLayout(); application.Dispatcher.Invoke(() => { }, DispatcherPriority.Render);
                var bitmap = new RenderTargetBitmap(980, 720, 96, 96, PixelFormats.Pbgra32); bitmap.Render(root);
                var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
                string path = Path.Combine(args[0], "Iron-" + shape + (reverse ? "-reverse" : "-forward") + ".png");
                using (FileStream stream = File.Create(path)) encoder.Save(stream);
                window.Close(); Console.WriteLine("PASS: " + path);
            }
            foreach (string mount in new[] { "RecessedChannelRadioButton", "DoublePadRadioButton" })
            foreach (bool reverse in new[] { false, true })
            {
                var window = (Window)Activator.CreateInstance(windowType, BindingFlags.Instance | BindingFlags.NonPublic,
                    null, new[] { section, (object)true, null }, null);
                var root = (FrameworkElement)window.Content;
                void Layout()
                {
                    root.Measure(new Size(980, 720)); root.Arrange(new Rect(0, 0, 980, 720)); root.UpdateLayout();
                    application.Dispatcher.Invoke(() => { }, DispatcherPriority.Render);
                }
                Layout();
                windowType.GetMethod("OnWindowLoaded", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(window, new object[] { window, new RoutedEventArgs(FrameworkElement.LoadedEvent) });
                ((CheckBox)window.FindName("DrawRailingCheckBox")).IsChecked = true;
                ((RadioButton)window.FindName("GlassRailingRadioButton")).IsChecked = true;
                ((RadioButton)window.FindName("FramelessGlassRadioButton")).IsChecked = true;
                ((RadioButton)window.FindName(mount)).IsChecked = true;
                ((CheckBox)window.FindName("ReverseSectionViewCheckBox")).IsChecked = reverse;
                windowType.GetField("_sectionCutPosition", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(window, reverse ? .84 : .12);
                Layout();
                windowType.GetMethod("UpdateInterface", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, null);
                Layout();
                var canvas = (Canvas)window.FindName("PreviewGeometryCanvas");
                if (canvas.Children.Count < 20) throw new InvalidOperationException("Preview did not render.");
                var bitmap = new RenderTargetBitmap(980, 720, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(root);
                var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
                string path = Path.Combine(args[0], mount + (reverse ? "-reverse" : "-forward") + ".png");
                using (FileStream stream = File.Create(path)) encoder.Save(stream);
                Console.WriteLine("PASS: " + path + " (" + canvas.Children.Count + " preview elements)");
                window.Close();
            }
            application.Shutdown();
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}

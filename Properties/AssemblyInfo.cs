using Autodesk.AutoCAD.Runtime;

[assembly: CommandClass(typeof(StairDrawer.Commands.StairCommands))]
[assembly: CommandClass(typeof(StairDrawer.Commands.RampCommands))]
[assembly: ExtensionApplication(typeof(StairDrawer.Initialization.StairExtensionApplication))]

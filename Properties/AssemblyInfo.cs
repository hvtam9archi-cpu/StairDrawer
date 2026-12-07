using Autodesk.AutoCAD.Runtime;

[assembly: CommandClass(typeof(StairDrawer.Commands.StairCommands))]
[assembly: CommandClass(typeof(StairDrawer.Commands.RampCommands))]
[assembly: CommandClass(typeof(StairDrawer.Commands.RailingCommands))]
[assembly: ExtensionApplication(typeof(StairDrawer.Initialization.StairExtensionApplication))]

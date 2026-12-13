using System;
using System.IO;
using UnityEditor;

/// <summary>Local explicit command queue for this upgrade, usable without a Unity MCP package.</summary>
[InitializeOnLoad]
public static class FarmingEditorCommands
{
    const string Command="Docs/Farming/editor-command.txt";
    static double next;
    static FarmingEditorCommands(){EditorApplication.update+=Tick;}
    static void Tick()
    {
        if(EditorApplication.timeSinceStartup<next||EditorApplication.isCompiling||EditorApplication.isUpdating)return;next=EditorApplication.timeSinceStartup+1;
        if(!File.Exists(Command))return;
        string value=File.ReadAllText(Command).Trim();File.Delete(Command);
        try
        {
            if(value=="build")FarmingUpgradeBuilder.Build();
            else if(value=="stop")EditorApplication.isPlaying=false;
            else throw new InvalidOperationException("Unknown farming command");
        }
        catch(Exception ex){File.WriteAllText("Docs/Farming/editor-error.txt",ex.ToString());UnityEngine.Debug.LogException(ex);}
    }
}

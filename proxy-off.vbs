' Silent launcher: runs the target .ps1 fully hidden (no console flash)
Option Explicit
Dim fso, sh, base, target
Set fso = CreateObject("Scripting.FileSystemObject")
Set sh  = CreateObject("WScript.Shell")
base   = fso.GetParentFolderName(WScript.ScriptFullName) & "\"
target = base & "off.ps1"
sh.Run "powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File """ & target & """", 0, False
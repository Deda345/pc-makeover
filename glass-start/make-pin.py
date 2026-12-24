"""Shortcut to Files that looks like File Explorer and belongs to the Files windows on the taskbar."""
import os,pythoncom
from win32com.shell import shell
from win32com.propsys import propsys,pscon
f=os.path.expandvars(r"%APPDATA%\Microsoft\Windows\Start Menu\Programs\Glass Start\File Explorer.lnk")
if os.path.exists(f) and not os.path.exists(r"C:\Users\dex\glass-start\pin-made.txt"): raise SystemExit("A File Explorer shortcut is already there, nothing changed")
l=pythoncom.CoCreateInstance(shell.CLSID_ShellLink,None,pythoncom.CLSCTX_INPROC_SERVER,shell.IID_IShellLink)
l.SetPath(os.path.expandvars(r"%LOCALAPPDATA%\Files\Files.App.Launcher.exe")); l.SetIconLocation(r"C:\Windows\explorer.exe",0); l.SetDescription("File Explorer")
s=l.QueryInterface(propsys.IID_IPropertyStore); s.SetValue(pscon.PKEY_AppUserModel_ID,propsys.PROPVARIANTType("Files_1y0xx7n9077q4!App")); s.Commit()
l.QueryInterface(pythoncom.IID_IPersistFile).Save(f,0); open(r"C:\Users\dex\glass-start\pin-made.txt","w").write(f); print("made",f)

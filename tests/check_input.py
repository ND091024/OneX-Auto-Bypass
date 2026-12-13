"""Run from the project root. Guard app, helper and setup against input dependencies."""
from pathlib import Path
import re
code = '\n'.join(p.read_text() for d in ('src','shared','launcher') for p in Path(d).glob('*.cs'))
for token in ('XInput','DirectInput','GameInput','Windows.Gaming.Input','GetAsyncKeyState',
              'RegisterHotKey','SetForegroundWindow','BringToFront','Activate(','SendInput',
              'SetWindowsHookEx','RegisterRawInputDevices','HidD_','joyGetPos','PostMessage',
              'keybd_event','mouse_event','AttachThreadInput','SetCursorPos','SendKeys'):
    assert token.lower() not in code.lower(),token
assert 'while (WindowAccess.IsSameWindow' not in code
assert 'ShowWithoutActivation { get { return true;' in code
assert 'Process.Start(' not in Path('launcher/UpdateInstall.cs').read_text()
assert 'UPDATE console.setting SET byPassPowerMode' in code
assert not re.search(r'UPDATE console.setting SET (?!byPassPowerMode=[01] WHERE byPassPowerMode=[01]")',code)
print('Input, window and installer source checks passed.')

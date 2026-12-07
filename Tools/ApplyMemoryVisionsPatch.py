#!/usr/bin/env python3
# Mourneveil v1.7.3 -- safe, narrow installation for our v1.7.2 prologue.
import argparse
import datetime
import hashlib
import shutil
import sys
from pathlib import Path

PACKAGE_ROOT = Path(__file__).resolve().parents[1]
PROLOGUE_REL = Path('Assets/Scripts/Prologue/MourneveilPrologue.cs')
NEW_FILES = [
    Path('Assets/Scripts/Prologue/MourneveilMemoryVisions.cs'),
    Path('Assets/Editor/MourneveilMemoryVisionsV173Setup.cs'),
] + [p.relative_to(PACKAGE_ROOT) for p in
    sorted((PACKAGE_ROOT/'Assets/Resources/Mourneveil/Memories').glob('Memory_*.png'))]

FIELD_ANCHOR = '        private Coroutine recoveryTransition;\n'
FIELD_REPLACEMENT = FIELD_ANCHOR + '''
        // v1.7.3 - Fragments of the Past; visual-only flashbacks after blood vials.
        [Header("v1.7.3 - Fragments of the Past")]
        [SerializeField] private MourneveilMemoryVisions memoryVisions;
'''

DRINK_ANCHOR = '            ApplyFirstThirstRecovery(consumedCount);\n'
DRINK_REPLACEMENT = DRINK_ANCHOR + '''
            // v1.7.3: optional, non-blocking visual flashback.  All original
            // narration, sprites, soul effects and hunger remain unchanged.
            if (memoryVisions == null)
                memoryVisions = GetComponent<MourneveilMemoryVisions>();
            if (memoryVisions != null && memoryVisions.isActiveAndEnabled)
                memoryVisions.PlayVision(consumedCount, reduceMotion);
'''

RESET_ANCHOR = '''            if (awakeningCinematic == null)
                awakeningCinematic = GetComponent<MourneveilAwakeningCinematic>();
            if (awakeningCinematic != null)
                awakeningCinematic.ClearVisuals();
'''
RESET_REPLACEMENT = '''            // v1.7.3: immediately dismiss any unfinished visual memory on restart.
            if (memoryVisions == null)
                memoryVisions = GetComponent<MourneveilMemoryVisions>();
            if (memoryVisions != null)
                memoryVisions.ResetVisions();

''' + RESET_ANCHOR

MARKER = '// v1.7.3 - Fragments of the Past; visual-only flashbacks'

def sha(data):
    return hashlib.sha256(data).hexdigest()

def patch(text):
    if MARKER in text:
        if 'memoryVisions.PlayVision(consumedCount, reduceMotion);' not in text or 'memoryVisions.ResetVisions();' not in text:
            raise ValueError('The v1.7.3 marker is present but code is incomplete. STOP; inspect file manually.')
        return text, False
    if not all(token in text for token in ('useAwakeningCinematicV17', 'emptySprite',
                                           'ApplyFirstThirstRecovery(consumedCount);',
                                           'public void RestartPrologue()')):
        raise ValueError('Expected v1.7.2 + v1.7.1 + v1.7 not found. STOP; no file changed.')
    replacements = ((FIELD_ANCHOR,FIELD_REPLACEMENT),
                    (DRINK_ANCHOR,DRINK_REPLACEMENT),
                    (RESET_ANCHOR,RESET_REPLACEMENT))
    for old,new in replacements:
        if text.count(old)!=1:
            raise ValueError('Anchor is missing or ambiguous: '+repr(old[:100])+'. STOP; nothing changed.')
        text=text.replace(old,new,1)
    return text, True

def main():
    parser=argparse.ArgumentParser(description='Install Fragments of the Past v1.7.3 in a Unity project (backup + exact anchors)')
    parser.add_argument('unity_project',type=Path,help='Unity root containing Assets/ and ProjectSettings/')
    parser.add_argument('--dry-run',action='store_true',help='Validate without writing files')
    args=parser.parse_args()
    root=args.unity_project.expanduser().resolve()
    if not (root/'Assets').is_dir() or not (root/'ProjectSettings').is_dir():
        raise ValueError('Not a Unity project: expected Assets and ProjectSettings folders at '+str(root))
    target=root/PROLOGUE_REL
    if not target.is_file():
        raise ValueError('Prologue missing: '+str(target))

    raw=target.read_bytes()
    has_bom=raw.startswith(b'\xef\xbb\xbf')
    txt=raw.decode('utf-8-sig')
    line_end='\r\n' if '\r\n' in txt else '\n'
    normalized=txt.replace('\r\n','\n')
    revised,needed=patch(normalized)
    revised=revised.replace('\n',line_end)
    new_data=(b'\xef\xbb\xbf' if has_bom else b'')+revised.encode('utf-8')

    if len(NEW_FILES)!=7:
        raise ValueError('Package is incomplete: expected 2 scripts and 5 PNG images')
    copy=[]
    for relative in NEW_FILES:
        source=PACKAGE_ROOT/relative
        dest=root/relative
        if not source.is_file():
            raise ValueError('Missing package asset: '+str(source))
        if dest.exists():
            if dest.is_dir() or sha(dest.read_bytes())!=sha(source.read_bytes()):
                raise ValueError('A DIFFERENT file exists at '+str(dest)+'; STOP to protect changes.')
        else:
            copy.append((source,dest))

    if args.dry_run:
        print('DRY_RUN_OK:', 'prologue patch needed' if needed else 'prologue already patched',
              '| new files to install:',len(copy),'| no changes made')
        return
    if not needed and not copy:
        print('ALREADY_PATCHED: v1.7.3 is complete. Nothing changed.')
        return

    if needed:
        timestamp=datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f')
        backup=root/'MourneveilBackups'/'Fragments_v173'/timestamp/PROLOGUE_REL
        backup.parent.mkdir(parents=True,exist_ok=True)
        shutil.copy2(target,backup)
        print('BACKUP:',backup)
    else:
        print('Existing prologue patch detected; installing only missing package assets.')

    for source,dest in copy:
        dest.parent.mkdir(parents=True,exist_ok=True)
        shutil.copy2(source,dest)
        print('INSTALLED:', dest.relative_to(root))

    if needed:
        temp=target.with_name(target.name+'.v173.tmp')
        temp.write_bytes(new_data)
        temp.replace(target)
        print('PATCHED:',PROLOGUE_REL)

    print('SUCCESS: Fragments of the Past v1.7.3. Reopen Unity and run the Setup menu. Save the scene.')

if __name__=='__main__':
    try:
        main()
    except (ValueError,OSError,UnicodeError) as e:
        print('STOP: '+str(e),file=sys.stderr)
        sys.exit(1)

#!/usr/bin/env python3
# Mourneveil v1.7: guard-rail Unity patcher for existing prologue v0.5.
# Usage: py Tools/ApplyAwakeningPatch.py "C:\\path\\to\\mourneveil" [--dry-run]
import argparse
import difflib
import hashlib
import shutil
import sys
from datetime import datetime
from pathlib import Path

PACKAGE = Path(__file__).resolve().parents[1]
MAIN_REL = Path('Assets/Scripts/Prologue/MourneveilPrologue.cs')
ADDITIONS = [
    Path('Assets/Scripts/Prologue/MourneveilAwakeningCinematic.cs'),
    Path('Assets/Editor/MourneveilPrologueV17Setup.cs'),
    *[Path('Assets/Resources/Mourneveil/Prologue') / f for f in (
      'Coffin_Inside.png','Chapel_Ceiling.png','Blood_Table.png','Eye_Vignette.png')]
]
SENTINEL = 'v1.7 - first-person coffin cinematic and chapel dialogue'


def replace_once(src, before, after, label):
    n = src.count(before)
    if n != 1:
        raise ValueError(f'Cannot safely patch [{label}]: expected 1 exact match, found {n}. '
                         'This prologue differs from packaged v0.5. Nothing changed.')
    return src.replace(before, after, 1)


def transform(src):
    fields = '''        // v1.7 - first-person coffin cinematic and chapel dialogue.
        // Existing fields, inspector references, vignette and vial logic stay intact.
        [Header("v1.7 - The Awakening")]
        [SerializeField] private bool useAwakeningCinematicV17 = true;
        [SerializeField] private MourneveilAwakeningCinematic awakeningCinematic;
        [Tooltip("Overrides only spoken dialogue at runtime; original serialized dialogue remains untouched.")]
        [SerializeField] private bool useChapelDialogueV17 = true;
        private static readonly PrologueDialogueLine[] ChapelDialogueV17 =
        {
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "Lucien...? Thank the night. You are awake."),
            new PrologueDialogueLine(PrologueSpeaker.Lucien, "Where... am I?"),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "A mourning chapel. Hidden far from the old road."),
            new PrologueDialogueLine(PrologueSpeaker.Lucien, "The coffin... Those bottles... Who left them?"),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "I did. I knew you would need blood when you woke."),
            new PrologueDialogueLine(PrologueSpeaker.Lucien, "And the castle? My family?"),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "The house fell. Your home was taken."),
            new PrologueDialogueLine(PrologueSpeaker.Lucien, "By whom?"),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "Hunters came in the night. The castle is not safe for us to return to."),
            new PrologueDialogueLine(PrologueSpeaker.Lucien, "And you... Who are you?"),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "Rowen. We were friends. We still are."),
            new PrologueDialogueLine(PrologueSpeaker.Lucien, "Then why does everything feel so empty?"),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "Those five bottles were enough to wake you, not sustain you."),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "There's a park beyond the chapel. Come. We must be careful.")
        };

'''
    src=replace_once(src,
      '        private ProloguePhase phase;\n',
      fields + '        private ProloguePhase phase;\n', 'new v1.7 fields')
    src=replace_once(src,
      '''        private void SetNarration(int consumedCount)
        {
            if (!useDynamicNarration || storyText == null ||
                narrationByConsumedVials == null || narrationByConsumedVials.Length == 0)
                return;
            int index = Mathf.Clamp(consumedCount, 0, narrationByConsumedVials.Length - 1);
            storyText.text = narrationByConsumedVials[index];
        }''',
      '''        private void SetNarration(int consumedCount)
        {
            if (storyText == null) return;
            if (useAwakeningCinematicV17 && consumedCount == 0)
            {
                // The old opening line claimed Lucien wakes BESIDE a coffin.
                // In the new canon he wakes INSIDE it, in the mourning chapel.
                storyText.text = "The candlelight is faint. Five bottles wait on the table.\\nSomeone left them for you.";
                return;
            }
            if (!useDynamicNarration ||
                narrationByConsumedVials == null || narrationByConsumedVials.Length == 0)
                return;
            int index = Mathf.Clamp(consumedCount, 0, narrationByConsumedVials.Length - 1);
            storyText.text = narrationByConsumedVials[index];
        }''', 'chapel first narration')
    src=replace_once(src,
      '''        private IEnumerator OpeningFade()
        {
            openingFadeInProgress = true;
            SetButtonsInteractable(false);
''',
      '''        private IEnumerator OpeningFade()
        {
            openingFadeInProgress = true;
            SetButtonsInteractable(false);

            // Cinematic is strictly BEFORE the existing five-vial sequence.
            // No changes to memory fragments, game state, dialogue panels,
            // hunger, knocks, or park transition. Missing component = old fade.
            if (useAwakeningCinematicV17)
            {
                if (awakeningCinematic == null)
                    awakeningCinematic = GetComponent<MourneveilAwakeningCinematic>();
                if (awakeningCinematic != null && awakeningCinematic.isActiveAndEnabled)
                {
                    SetImageAlpha(blackFadeOverlay, 0f);
                    yield return StartCoroutine(awakeningCinematic.Play(reduceMotion));
                    if (phase != ProloguePhase.Drinking) yield break;
                    openingFadeInProgress = false;
                    SetButtonsInteractable(true);
                    ShowMemory("Who am I...?");
                    openingFade = null;
                    yield break;
                }
                Debug.LogWarning("[Prologue v1.7] Missing MourneveilAwakeningCinematic on _Prologue. Using old intro fade.", this);
            }
''', 'opening hook')
    src=replace_once(src,
      '''        private int DialogueCount()
        {
            if (useCharacterDialogue && characterDialogue != null && characterDialogue.Length > 0)''',
      '''        private int DialogueCount()
        {
            if (useChapelDialogueV17) return ChapelDialogueV17.Length;
            if (useCharacterDialogue && characterDialogue != null && characterDialogue.Length > 0)''', 'dialogue count')
    src=replace_once(src,
      '''        private string DialogueTextAt(int index)
        {
            if (useCharacterDialogue && characterDialogue != null && characterDialogue.Length > 0)''',
      '''        private string DialogueTextAt(int index)
        {
            if (useChapelDialogueV17) return ChapelDialogueV17[index].text;
            if (useCharacterDialogue && characterDialogue != null && characterDialogue.Length > 0)''', 'dialogue text')
    src=replace_once(src,
      '''        private PrologueSpeaker SpeakerAt(int index)
        {
            if (useCharacterDialogue && characterDialogue != null && characterDialogue.Length > 0)''',
      '''        private PrologueSpeaker SpeakerAt(int index)
        {
            if (useChapelDialogueV17) return ChapelDialogueV17[index].speaker;
            if (useCharacterDialogue && characterDialogue != null && characterDialogue.Length > 0)''', 'dialogue speaker')
    src=replace_once(src,
      'speakerNameText.text = speaker == PrologueSpeaker.Lucien ? "Lucien" : "Rowan";',
      'speakerNameText.text = speaker == PrologueSpeaker.Lucien ? "Lucien" : "Rowen";',
      'display-name Rowen')
    src=replace_once(src,
      '''            StopAllCoroutines();
            RestoreVialVisual();''',
      '''            if (awakeningCinematic == null)
                awakeningCinematic = GetComponent<MourneveilAwakeningCinematic>();
            if (awakeningCinematic != null)
                awakeningCinematic.ClearVisuals();
            StopAllCoroutines();
            RestoreVialVisual();''', 'reset cinematic')
    src=replace_once(src,
      '''            storyText.text = "The stone is cold. You open your eyes beside a coffin.\\nThere are bottles filled with blood.";''',
      '''            storyText.text = useAwakeningCinematicV17
                ? "The candlelight is faint. Five bottles wait on the table."
                : "The stone is cold. You open your eyes beside a coffin.\\nThere are bottles filled with blood.";''', 'restart line')
    return src


def sha(path): return hashlib.sha256(path.read_bytes()).digest()

def main():
    parser=argparse.ArgumentParser(description='Safe Mourneveil v1.7 prologue patcher')
    parser.add_argument('unity_project',type=Path)
    parser.add_argument('--dry-run',action='store_true')
    args=parser.parse_args()
    root=args.unity_project.expanduser().resolve()
    target=root/MAIN_REL
    if not (root/'Assets').is_dir() or not target.is_file():
        parser.error('Invalid Unity project or missing Assets/Scripts/Prologue/MourneveilPrologue.cs')
    original=target.read_text(encoding='utf-8-sig')
    already=SENTINEL in original
    if already:
        print('INFO: v1.7 script already installed: not patching it again.')
        updated=original
    else:
        if 'private void SetupVialHover()' not in original or 'private IEnumerator OpeningFade()' not in original:
            parser.error('This script does not look like prologue v0.5; refusing unsafe patch. See README.')
        try: updated=transform(original)
        except ValueError as ex: parser.error(str(ex))
    for rel in ADDITIONS:
        p=PACKAGE/rel
        if not p.is_file(): parser.error('Incomplete archive; missing '+str(rel))
        dest=root/rel
        if dest.exists() and sha(dest)!=sha(p):
            parser.error(f'Refusing to overwrite customized file: {dest}')
    if args.dry_run:
        changes=sum(1 for _ in difflib.unified_diff(original.splitlines(),updated.splitlines()))
        print('DRY RUN: source patch valid; unified diff lines:',changes)
        print('DRY RUN: required added files:',len(ADDITIONS))
        return
    if not already:
        stamp=datetime.now().strftime('%Y%m%d_%H%M%S_%f')
        backup=root/'MourneveilBackups'/'Awakening_v17'/stamp/MAIN_REL.name
        backup.parent.mkdir(parents=True,exist_ok=True)
        shutil.copy2(target,backup)
        target.write_text(updated,encoding='utf-8')
        print('Backed up original to:',backup)
    for rel in ADDITIONS:
        src=PACKAGE/rel;dst=root/rel
        if not dst.exists():
            dst.parent.mkdir(parents=True,exist_ok=True)
            shutil.copy2(src,dst)
            print('Added:',rel)
    print('SUCCESS: v1.7 installed. Open Crypt_Intro in Unity, then Tools > Mourneveil > Prologue v1.7 > Attach cinematic.')
    print('NOTE: Your scene and existing Inspector references have not been overwritten.')

if __name__=='__main__':main()

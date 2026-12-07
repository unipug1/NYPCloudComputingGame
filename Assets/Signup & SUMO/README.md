# Sign-up + SUMO (edit here)

Everything for **signing up** and the **SUMO hand-off** is in this folder.

| File | What it does |
|---|---|
| `FrontEndUI.Signup.cs` | When guests are asked to sign up (after quest 1 / quest 3), the pop-up wording, and what happens on **Sign up**. (Same class as `FrontEndUI.cs`, split out so you only touch this part.) |
| `FirebaseService.cs` | Saves / loads players in Firebase (Project ID + API key are set on **GameSystems > FirebaseService** in the Inspector). |
| `AccountManager.cs` | Local accounts on this device (used when Firebase isn't set up), email check, guest mode. |
| `SumoSettings.cs` | The SUMO link (`https://sumo.nypcloud.com`). The Harness game opens this. |
| `HarnessOpener.cs` | Opens the Harness mini-game from a map object. |
| `WebClipboard.cs` + `WebClipboard.jslib` | Copies the player's prompt to the clipboard in the web build (so they can paste it into SUMO). |

Still to do (20 Nov meeting): show SUMO **inside** the game instead of opening a new browser tab,
and the sign-up disclaimer text says name + email only (add "school" if we add a school field).

The sign-up **screen layout** (buttons, text boxes, disclaimer) is built by Tools > Front End > Build (`FrontEndBuilder.cs`).

## Passwords (Dec 2026)

Accounts now need a **password** (at least 6 characters). The password is never stored or sent as typed:
`AccountManager.HashPassword` makes a salted PBKDF2 hash, and Firestore stores `salt` + `hash` next to name / email.
The password boxes are added under the email box at runtime (`FrontEndUI.EnsurePasswordFields`).

### Firestore rules (paste in Firebase console > Firestore Database > Rules)

The old rules refuse the new `salt` / `hash` fields (403). Until they are updated, new accounts are saved on the
booth device only. Suggested rules:

```
rules_version = '2';
service cloud.firestore {
  match /databases/{database}/documents {
    match /players/{id} {
      allow get: if true;
      allow create: if request.resource.data.keys().hasOnly(['name', 'email', 'salt', 'hash', 'createdAt', 'done']);
      // progress saves; or taking over an old account that has no password yet
      allow update: if request.resource.data.diff(resource.data).affectedKeys().hasOnly(['done', 'updatedAt'])
                    || !('hash' in resource.data);
      allow list, delete: if false;
    }
  }
}
```

### Reset the login database
- Firebase: console > Firestore Database > `players` > ⋮ > **Delete collection** (the game's web key can't list/delete).
- Devices: the game uses new save keys, so old email-only accounts on every browser are already gone.
- Editor: Tools > Open House > Reset Login Database.
- Old accounts without a password are ignored anyway: signing up again with that email replaces them.

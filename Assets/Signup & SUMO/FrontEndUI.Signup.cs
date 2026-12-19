using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

// SIGN-UP part of the home / front-end UI (the rest is in FrontEndUI.cs - same class, split in two files).
// Edit here: when guests are asked to sign up, the pop-up wording, and what happens when they press Sign up.
// Saving to Firebase is in FirebaseService.cs, local accounts in AccountManager.cs (both in this folder).
public partial class FrontEndUI
{
    // ---------------- sign-up pop-up during the game ----------------
    void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        if (isActiveAndEnabled) StartCoroutine(CheckSoon());
    }

    IEnumerator CheckSoon()
    {
        yield return new WaitForSeconds(0.6f);   // let the map load and the player arrive first
        CheckSignupPrompt();
    }

    // Guests used to get "SAVE YOUR PROGRESS" after a quest and "CLAIM YOUR REWARD" at the end. Turned off
    // (playtest feedback): the official game has no guests, and the demo shouldn't interrupt the story.
    const bool PromptGuestsToSignUp = false;

    // guests only, only on the map, once per milestone
    void CheckSignupPrompt()
    {
        if (!PromptGuestsToSignUp) return;
        if (AccountManager.LoggedIn || !startedThisSession || frontEndRoot.activeSelf || !InMap()) return;
        var qm = QuestManager.Instance;
        if (qm == null || askToSignUpAfter == null || askToSignUpAfter.Length == 0) return;

        int done = qm.CompletedNames().Count;
        int asked = PlayerPrefs.GetInt(ASKED_KEY, 0);
        int due = 0, last = 0;
        foreach (var n in askToSignUpAfter)
        {
            last = Mathf.Max(last, n);
            if (done >= n && n > asked) due = Mathf.Max(due, n);
        }
        if (due == 0) return;

        PlayerPrefs.SetInt(ASKED_KEY, due); PlayerPrefs.Save();
        if (due >= last)          // end of the game: signing up is required (no "Maybe later")
            OpenSignupPopup("CLAIM YOUR REWARD",
                "You cleared " + done + " quests! Sign up to finish the game and get your e-certificate. Your progress comes with you.", true);
        else
            OpenSignupPopup("SAVE YOUR PROGRESS",
                "Quest complete! Sign up to keep your progress and get your e-certificate when you finish.");
    }

    [ContextMenu("Test: show sign-up pop-up")]
    public void TestSignupPopup() => OpenSignupPopup("SAVE YOUR PROGRESS", "Quest complete! Sign up to keep your progress and get your e-certificate when you finish.");

    public void OpenSignupPopup(string title, string reason, bool required = false)
    {
        inGamePopup = true;
        signupRequired = required;
        SetSkipButtons(!required && BuildFlavor.Demo);   // official release: no "Maybe later"
        frontEndRoot.SetActive(true);
        if (homeBackground) homeBackground.SetActive(false);   // show the game behind the dimmed pop-up
        if (signupTitle) signupTitle.text = title;
        if (signupReason) signupReason.text = reason;
        BlockPlayer(true);
        ShowSignup();
    }

    // "Maybe later" / back arrow on the sign-up panel
    public void SkipSignup()
    {
        if (signupRequired && inGamePopup) return;      // end-of-game sign-up can't be skipped
        if (inGamePopup) CloseGamePopup(); else ShowHome();
    }

    bool signupRequired;

    // shows / hides every button on the sign-up panel that skips it ("Maybe later", back arrow)
    void SetSkipButtons(bool on)
    {
        if (signupPanel == null) return;
        foreach (var b in signupPanel.GetComponentsInChildren<UnityEngine.UI.Button>(true))
            for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++)
                if (b.onClick.GetPersistentMethodName(i) == nameof(SkipSignup))
                {
                    b.gameObject.SetActive(on);
                    var label = b.GetComponentInChildren<TMP_Text>(true);
                    if (label != null && label.text.Trim().Length > 2) label.text = inGamePopup ? "MAYBE LATER" : "BACK";
                    break;
                }
    }

    void CloseGamePopup()
    {
        inGamePopup = false;
        signupRequired = false;
        SetSkipButtons(true);
        if (homeBackground) homeBackground.SetActive(true);
        HideFrontEnd();
    }

    // after signing up / logging in from the pop-up: keep the quests done as a guest
    void JoinFromGame(List<string> onlineProgress)
    {
        var qm = QuestManager.Instance;
        if (qm != null)
        {
            var guestDone = qm.CompletedNames();
            qm.LoadProgress(AccountManager.Current.email);
            qm.MergeCompleted(onlineProgress);
            qm.MergeCompleted(guestDone);         // saves to this device + Firebase
            PlayerPrefs.DeleteKey("nyp_oh_progress_guest");   // now on the account; the next guest starts fresh
        }
        if (playerNameText) playerNameText.text = AccountManager.DisplayName;
        CloseGamePopup();
    }

    // ---------------- sign up ----------------
    public void SubmitSignup()
    {
        if (busy) return;
        string name = signupName.text.Trim(), email = signupEmail.text.Trim();
        string password = signupPassword != null ? signupPassword.text : "";
        string phone = signupPhone != null ? AccountManager.CleanPhone(signupPhone.text) : "";
        if (name.Length == 0 && email.Length == 0 && string.IsNullOrEmpty(password))
        { signupError.text = "Please fill in your name, email and password (*)."; Focus(signupName); return; }
        if (name.Length == 0) { signupError.text = "Please enter your name."; Focus(signupName); return; }
        if (email.Length == 0) { signupError.text = "Please enter your email."; Focus(signupEmail); return; }
        if (!AccountManager.ValidEmail(email)) { signupError.text = "Please enter a valid email."; Focus(signupEmail); return; }
        var pwErr = AccountManager.CheckPassword(password);
        if (pwErr != null) { signupError.text = pwErr; Focus(signupPassword); return; }
        if (phone == null) { signupError.text = "That phone number doesn't look right (e.g. 9123 4567) - or leave it empty."; Focus(signupPhone); return; }

        if (Fb == null)                         // no Firebase set up yet: device only
        {
            var err = AccountManager.SignUp(name, email, password, phone);
            if (err != null) { signupError.text = err; return; }
            SignedUp();
            return;
        }

        busy = true; signupError.text = "Creating your account...";
        string salt = AccountManager.NewSalt(), hash = AccountManager.HashPassword(password, salt);
        Fb.SignUp(name, email, salt, hash, phone, err =>
        {
            busy = false;
            if (err == FirebaseService.Refused)
            {
                // Firestore rules don't accept the password fields yet: keep the account on this device for now
                Debug.LogWarning("[Signup] Firebase refused the new account (update the Firestore rules - see Assets/Signup & SUMO/README.md). Saved on this device only.");
                var localErr = AccountManager.SignUp(name, email, password, phone);
                if (localErr != null) { signupError.text = localErr; return; }
                SignedUp();
                return;
            }
            if (err != null) { signupError.text = err; return; }
            AccountManager.UseAccount(name, email, salt, hash);
            Fb.RecordLogin(email);
            SignedUp();
        });
    }

    static void Focus(TMP_InputField f) { if (f != null) { f.Select(); f.ActivateInputField(); } }

    // ---------------- after signing up: keep playing, or hand the game to the next visitor ----------------
    void SignedUp()
    {
        if (!inGamePopup) { StartGame(null); return; }
        JoinFromGame(null);
        AskToContinue();
    }

    void AskToContinue()
    {
        var qm = QuestManager.Instance;
        int left = qm != null ? qm.quests.FindAll(q => q.type == QuestType.Main && !q.completed && !QuestManager.IsOptional(q)).Count : 0;
        if (left == 0) return;      // everything's done: EndGameFlow asks about the Hall of Fame instead
        string name = AccountManager.DisplayName;
        string body = left > 0
            ? "Welcome, " + name + "! Your progress is saved to your account.\n\nYou have " + left + " quest" + (left == 1 ? "" : "s") +
              " left. Keep playing to finish them, or end here and the game will reset for the next visitor."
            : "Welcome, " + name + "! Your progress is saved to your account.\n\nKeep exploring the Hall of Fame, or end here and the game will reset for the next visitor.";
        OHPopup.Ask("YOU'RE SIGNED UP!", body, "Continue playing", "End & reset",
            null,
            () => OHPopup.Show("THANKS FOR PLAYING!",
                "Thanks for visiting NYP, " + name + "! Your progress is saved.\n\nThe game is resetting for the next visitor.",
                null, 0f, 4f, "OK", () => { if (PauseMenu.Instance != null) PauseMenu.Instance.NewVisitor(); }));
    }
}

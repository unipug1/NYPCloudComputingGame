using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

// Home screen (Login / Play as guest / Credits) and the in-game sign-up pop-up.
// Sign-up is NOT on the home screen: guests are asked to sign up on the map after finishing
// their 1st quest (save progress) and their 3rd quest (claim the reward). Built by Tools > Front End > Build.
// Saves sign-ups to Firebase when GameSystems > FirebaseService has a Project ID + API key,
// otherwise falls back to saving on this device only.
public partial class FrontEndUI : MonoBehaviour
{
    [Header("Roots")]
    public GameObject frontEndRoot;     // whole home screen (background + panels)
    public GameObject gameHudRoot;      // progress bar + quest panel (shown after Play)

    [Header("Panels")]
    public GameObject homePanel;
    public GameObject loginPanel;
    public GameObject signupPanel;
    public GameObject creditsPanel;

    [Header("Home buttons")]
    public GameObject loggedOutButtons; // LOGIN / SIGN UP / PLAY AS GUEST / CREDITS
    public GameObject loggedInButtons;  // PLAY / CREDITS / LOG OUT
    public TMP_Text welcomeText;

    [Header("Login")]
    public TMP_InputField loginEmail;
    public TMP_InputField loginPassword;
    public TMP_Text loginError;

    [Header("Sign up")]
    public TMP_InputField signupName;
    public TMP_InputField signupEmail;
    public TMP_InputField signupPassword;
    public TMP_Text signupError;

    [Header("HUD")]
    public TMP_Text playerNameText;

    [Header("Sign-up pop-up (guests, on the map, after finishing quests)")]
    public GameObject homeBackground;           // hidden while the pop-up shows over the game
    public TMP_Text signupTitle;
    public TMP_Text signupReason;
    public TMP_Text loginAltLabel;              // bottom button on the login panel
    [Tooltip("Ask guests to sign up after this many quests are done. The last number is the reward prompt.")]
    public int[] askToSignUpAfter = { 1, 3 };
    const string ASKED_KEY = "nyp_oh_signup_asked";
    bool inGamePopup;                            // sign-up / login opened from the game, not the home screen

    bool busy;
    static bool startedThisSession;     // don't show the home screen again when coming back from a minigame

    public static FrontEndUI Instance { get; private set; }
    public static event System.Action OnGameStarted;     // home screen closed, player is in the game (controls help listens)

    void Awake() { Instance = this; EnsurePasswordFields(); PlainEmailBoxes(); }

    // Phone browsers crash Unity's on-screen keyboard on "email" type boxes (they can't move the cursor),
    // so every email box is a plain text box (email checking is done by AccountManager.ValidEmail anyway).
    void PlainEmailBoxes()
    {
        foreach (var f in GetComponentsInChildren<TMP_InputField>(true))
            if (f.contentType == TMP_InputField.ContentType.EmailAddress || f.keyboardType == TouchScreenKeyboardType.EmailAddress)
            {
                f.contentType = TMP_InputField.ContentType.Standard;
                f.keyboardType = TouchScreenKeyboardType.Default;
                f.ForceLabelUpdate();
            }
        foreach (var f in new[] { loginEmail, signupEmail })
            if (f != null && f.contentType == TMP_InputField.ContentType.EmailAddress)
            { f.contentType = TMP_InputField.ContentType.Standard; f.keyboardType = TouchScreenKeyboardType.Default; }
    }

    // Password boxes: made here at runtime under the email box (so the scene/prefab doesn't need rebuilding).
    // If the front end is rebuilt with Tools > Front End, the builder makes them and this does nothing.
    void EnsurePasswordFields()
    {
        if (loginPassword == null && loginEmail != null)
            loginPassword = AddPasswordBelow(loginEmail, "Password", "Your password");
        if (signupPassword == null && signupEmail != null)
            signupPassword = AddPasswordBelow(signupEmail, "Password (at least " + AccountManager.MinPasswordLength + " characters)", "Make a password");
    }

    static TMP_InputField AddPasswordBelow(TMP_InputField email, string labelText, string placeholder)
    {
        const float D = 140f;
        var er = (RectTransform)email.transform;
        var panel = (RectTransform)er.parent;
        float emailY = er.anchoredPosition.y;

        // make room: everything below the email box moves down, the panel grows (and stays centred)
        foreach (RectTransform c in panel)
            if (c != er && c.anchorMin == c.anchorMax && c.anchoredPosition.y < emailY - 1f)
                c.anchoredPosition -= new Vector2(0, D);
        panel.sizeDelta += new Vector2(0, D);
        panel.anchoredPosition += new Vector2(0, D / 2f);

        // label: copy of the "Email" label
        TMP_Text emailLabel = null;
        foreach (RectTransform c in panel)
        {
            var t = c.GetComponent<TMP_Text>();
            if (t != null && c.name.Contains("EmailLabel")) { emailLabel = t; break; }
        }
        if (emailLabel != null)
        {
            var l = Instantiate(emailLabel.gameObject, panel).GetComponent<TMP_Text>();
            l.name = "PasswordLabel"; l.text = labelText;
            ((RectTransform)l.transform).anchoredPosition = ((RectTransform)emailLabel.transform).anchoredPosition - new Vector2(0, D);
        }

        var go = Instantiate(email.gameObject, panel);
        go.name = "PasswordInput";
        var rt = (RectTransform)go.transform;
        rt.anchoredPosition = er.anchoredPosition - new Vector2(0, D);
        var f = go.GetComponent<TMP_InputField>();
        f.text = "";
        f.contentType = TMP_InputField.ContentType.Password;
        f.inputType = TMP_InputField.InputType.Password;
        f.asteriskChar = '*';
        f.characterLimit = 64;
        if (f.placeholder is TMP_Text ph) ph.text = placeholder;
        f.ForceLabelUpdate();
        return f;
    }

    FirebaseService Fb => FirebaseService.Instance != null && FirebaseService.Instance.IsConfigured ? FirebaseService.Instance : null;

    void Start()
    {
        if (QuestManager.Instance != null) QuestManager.Instance.OnQuestsChanged += CheckSignupPrompt;
        SceneManager.sceneLoaded += OnSceneLoaded;

        if (startedThisSession) { HideFrontEnd(); return; }

        // testing a minigame scene directly (not the map): skip the home screen, play as the last player / guest
        if (!InMap())
        {
            AccountManager.RestoreSession();
            if (!AccountManager.LoggedIn) AccountManager.PlayAsGuest();
            StartGame(null);
            return;
        }
        AccountManager.RestoreSession();
        frontEndRoot.SetActive(true);
        if (gameHudRoot) gameHudRoot.SetActive(false);
        BlockPlayer(true);
        ShowHome();
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (QuestManager.Instance != null) QuestManager.Instance.OnQuestsChanged -= CheckSignupPrompt;
    }

    static bool InMap()
    {
        var nav = QuestNavigator.Instance;
        return nav == null || SceneManager.GetActiveScene().name == nav.mapSceneName;
    }

    // ---------------- navigation ----------------
    void Show(GameObject panel)
    {
        homePanel.SetActive(panel == homePanel);
        loginPanel.SetActive(panel == loginPanel);
        signupPanel.SetActive(panel == signupPanel);
        creditsPanel.SetActive(panel == creditsPanel);
    }

    public void ShowHome()
    {
        Show(homePanel);
        bool inGame = AccountManager.LoggedIn;
        loggedOutButtons.SetActive(!inGame);
        loggedInButtons.SetActive(inGame);
        // official build: no "Play as guest" - that button becomes SIGN UP (PlayAsGuest opens sign-up instead)
        if (!BuildFlavor.AllowGuest)
            foreach (var b in loggedOutButtons.GetComponentsInChildren<UnityEngine.UI.Button>(true))
                for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++)
                    if (b.onClick.GetPersistentMethodName(i) == nameof(PlayAsGuest)) { MakeSignupButton(b); break; }
        welcomeText.text = inGame ? "Welcome back, " + AccountManager.DisplayName + "!" : "";
    }

    static void MakeSignupButton(UnityEngine.UI.Button b)
    {
        var art = Resources.LoadAll<Sprite>("UI/btn_signup");      // Assets/Resources/UI/btn_signup.png
        var img = b.targetGraphic as UnityEngine.UI.Image;
        if (art.Length > 0 && img != null)
        {
            img.sprite = art[0];
            b.transition = UnityEngine.UI.Selectable.Transition.ColorTint;   // the old hover art says "Play as guest"
            var cb = b.colors; cb.normalColor = Color.white; cb.highlightedColor = new Color(0.85f, 0.92f, 1f); cb.pressedColor = new Color(0.7f, 0.8f, 0.9f); cb.selectedColor = Color.white;
            b.colors = cb;
        }
        else b.gameObject.SetActive(false);
    }

    public void ShowLogin()
    {
        Show(loginPanel);
        if (loginAltLabel) loginAltLabel.text = inGamePopup || !BuildFlavor.AllowGuest ? "NEW HERE? SIGN UP" : "NEW HERE? PLAY AS GUEST";
        loginError.text = "";
        loginEmail.text = "";
        if (loginPassword) loginPassword.text = "";
        loginEmail.Select();
    }

    public void ShowSignup()
    {
        Show(signupPanel);
        signupError.text = "";
        signupName.text = ""; signupEmail.text = "";
        if (signupPassword) signupPassword.text = "";
        signupName.Select();
    }

    public void ShowCredits() => Show(creditsPanel);

    // login panel: back arrow
    public void LoginBack()
    {
        if (inGamePopup) Show(signupPanel); else ShowHome();
    }

    // login panel: bottom button ("play as guest" on the home screen, "sign up" during the game)
    public void LoginAlt()
    {
        if (inGamePopup) Show(signupPanel);
        else if (!BuildFlavor.AllowGuest) ShowSignupFromHome();
        else PlayAsGuest();
    }

    // official build: make an account from the home screen (before playing)
    public void ShowSignupFromHome()
    {
        if (signupTitle) signupTitle.text = "CREATE YOUR ACCOUNT";
        if (signupReason) signupReason.text = "Make a free account to play. Your progress is saved and we can send your e-certificate when you finish.";
        SetSkipButtons(true);       // "BACK" to the home screen
        ShowSignup();
    }

    // sign-up pop-up + sign-up submit live in "Assets/Signup & SUMO/FrontEndUI.Signup.cs"

    // ---------------- login ----------------
    public void SubmitLogin()
    {
        if (busy) return;
        string email = loginEmail.text.Trim();
        string password = loginPassword != null ? loginPassword.text : "";
        if (!AccountManager.ValidEmail(email)) { loginError.text = "Please enter a valid email."; return; }
        if (password.Length == 0) { loginError.text = "Please enter your password."; return; }

        if (Fb == null)
        {
            var err = AccountManager.Login(email, password);
            if (err != null) { loginError.text = err; return; }
            if (inGamePopup) JoinFromGame(null); else StartGame(null);
            return;
        }

        busy = true; loginError.text = "Logging in...";
        Fb.Login(email, password, (err, name, done, salt, hash) =>
        {
            busy = false;
            // an account that could only be saved on this device (Firebase refused it) still logs in here
            if (err != null && AccountManager.Login(email, password) == null) { if (inGamePopup) JoinFromGame(null); else StartGame(null); return; }
            if (err != null) { loginError.text = err; return; }
            AccountManager.UseAccount(name, email, salt, hash);
            Fb.RecordLogin(email);
            if (inGamePopup) JoinFromGame(done); else StartGame(done);
        });
    }

    public void PlayAsGuest()
    {
        if (!BuildFlavor.AllowGuest) { ShowSignupFromHome(); return; }
        AccountManager.PlayAsGuest();
        StartGame(null);
    }

    public void Play() => StartGame(null);   // already logged in

    public void LogOut()
    {
        AccountManager.LogOut();
        ShowHome();
    }

    void StartGame(List<string> onlineProgress)
    {
        startedThisSession = true;
        // quick fade from the home screen into the game
        if (ScreenFader.Instance != null && frontEndRoot.activeSelf) ScreenFader.Instance.Cover(HideFrontEnd);
        else HideFrontEnd();
        if (playerNameText) playerNameText.text = AccountManager.LoggedIn ? AccountManager.DisplayName : "Guest";
        if (QuestManager.Instance != null)
        {
            QuestManager.Instance.LoadProgress(AccountManager.LoggedIn ? AccountManager.Current.email : "guest");
            QuestManager.Instance.MergeCompleted(onlineProgress);
        }
    }

    void HideFrontEnd()
    {
        frontEndRoot.SetActive(false);
        if (gameHudRoot) gameHudRoot.SetActive(true);
        BlockPlayer(false);
        CheckSignupPrompt();       // e.g. a guest coming back with quests already done
        OnGameStarted?.Invoke();
    }

    // call this to go back to the home screen from the game (e.g. a pause menu)
    public void BackToHome()
    {
        startedThisSession = false;
        frontEndRoot.SetActive(true);
        if (gameHudRoot) gameHudRoot.SetActive(false);
        BlockPlayer(true);
        ShowHome();
    }

    // Tab jumps to the next box on the login / sign-up forms
    void TabBetweenFields()
    {
#if ENABLE_INPUT_SYSTEM
        var k = UnityEngine.InputSystem.Keyboard.current;
        if (k == null || !k.tabKey.wasPressedThisFrame) return;
#else
        if (!Input.GetKeyDown(KeyCode.Tab)) return;
#endif
        var order = new[] { signupName, signupEmail, signupPassword, loginEmail, loginPassword };
        for (int i = 0; i < order.Length; i++)
        {
            if (order[i] == null || !order[i].isFocused) continue;
            var next = i == 0 ? signupEmail : i == 1 ? signupPassword : i == 2 ? signupName : i == 3 ? loginPassword : loginEmail;
            if (next != null) { next.Select(); next.ActivateInputField(); }
            return;
        }
    }

    // stop the map player walking around behind the home screen
    static void BlockPlayer(bool blocked)
    {
        var pm = FindFirstObjectByType<PlayerMovement>();
        if (pm != null) pm.SetMovementBlocked(blocked);
    }

    void Update()
    {
        TabBetweenFields();
        // Enter submits whichever form is open
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        bool enter = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
#else
        bool enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
#endif
        if (!enter || !frontEndRoot.activeInHierarchy) return;
        if (loginPanel.activeInHierarchy) SubmitLogin();
        else if (signupPanel.activeInHierarchy) SubmitSignup();
    }
}

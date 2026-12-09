using UnityEngine;

// On the lobby Nimbus: once every quest is done, finishing a chat with Nimbus brings up the
// end-of-game choice (Hall of Fame for 3 minutes, or end now). Hooked up by Build Map Gameplay.
public class NimbusFinish : MonoBehaviour
{
    public void Talked() => EndGameFlow.NimbusTalked();
}

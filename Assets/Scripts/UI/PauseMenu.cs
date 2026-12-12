using UnityEngine;
namespace LostKingdom
{
    public class PauseMenu : MonoBehaviour
    {
        void Update() { if (GameManager.Instance && DemoInput.Pause) GameManager.Instance.Pause(GameManager.Instance.State != GameManager.GameState.Paused); }
    }
}

using UnityEngine;
using UnityEngine.InputSystem;
using Unity.XR.CoreUtils;

public sealed class MenuOpcions : MonoBehaviour
{
    [SerializeField] private GameObject bookPrefab;
    [SerializeField] private Camera headCamera;

    private InputAction startGameAction;

    private void OnEnable()
    {
        startGameAction = new InputAction("StartGame", InputActionType.Button);
        startGameAction.AddBinding("<Keyboard>/enter");
        startGameAction.AddBinding("<Keyboard>/space");
        startGameAction.performed += OnStartGame;
        startGameAction.Enable();
    }

    private void Start()
    {
        if (headCamera == null)
            headCamera = Camera.main;

        if (headCamera == null)
        {
            Debug.LogError("No s'ha trobat la càmera del jugador.", this);
            return;
        }

        PlacePlayerInFrontOfSign();

        MenuPausa pauseMenu = GetComponent<MenuPausa>();
        if (pauseMenu == null)
            pauseMenu = gameObject.AddComponent<MenuPausa>();
        pauseMenu.Initialize(bookPrefab, headCamera);
    }

    private void OnDisable()
    {
        if (startGameAction == null)
            return;

        startGameAction.performed -= OnStartGame;
        startGameAction.Disable();
        startGameAction.Dispose();
        startGameAction = null;
    }

    private void OnStartGame(InputAction.CallbackContext context)
    {
        jugar();
    }

    public void jugar()
    {
        if (headCamera == null)
            headCamera = Camera.main;

        if (headCamera == null)
        {
            Debug.LogError("No s'ha trobat la càmera del jugador per començar.", this);
            return;
        }

        LevelController levelController = GetComponent<LevelController>();
        if (levelController == null)
        {
            Debug.LogError("Falta el gestor de nivells en l'objecte del menú inicial.", this);
            return;
        }

        levelController.Begin(headCamera);
    }

    public void nivells()
    {
        jugar();
    }

    public void exit()
    {
        Application.Quit();
    }

    private void PlacePlayerInFrontOfSign()
    {
        XROrigin xrOrigin = headCamera.GetComponentInParent<XROrigin>();
        if (xrOrigin == null)
        {
            Debug.LogError("La càmera del jugador no forma part d'un XROrigin.", this);
            return;
        }

        Transform playerRoot = xrOrigin.transform;

        Vector3 signFacing = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (signFacing.sqrMagnitude < 0.001f)
            signFacing = Vector3.forward;
        signFacing.Normalize();

        Vector3 playerPosition = transform.position + signFacing * 2.2f;
        playerPosition.y = playerRoot.position.y;
        playerRoot.SetPositionAndRotation(
            playerPosition,
            Quaternion.LookRotation(-signFacing, Vector3.up));
    }
}

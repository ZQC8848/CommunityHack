using UnityEngine;

public class SpellbookActiveStateController : MonoBehaviour
{
    [Header("Spellbook")]
    [SerializeField] GameObject spellbookObject;
    [SerializeField] Transform activationRoot;
    [SerializeField] Transform lookTarget;
    [SerializeField] bool hideOnStart = true;
    [SerializeField] bool followActivePalm = true;
    [SerializeField] bool deactivateWhenPalmNotOpen;

    [Header("Hands")]
    [SerializeField] HandInput leftHandInput;
    [SerializeField] HandInput rightHandInput;
    [SerializeField] Transform leftPalmOverride;
    [SerializeField] Transform rightPalmOverride;

    [Header("Palm Activation")]
    [SerializeField] Camera mainCamera;
    [SerializeField] float activationCheckInterval = 0.1f;
    [SerializeField] float palmFacingCameraMaxAngle = 45f;
    [SerializeField] bool useNegativePalmYAxis;
    [SerializeField] Vector3 palmLocalPositionOffset;
    [SerializeField] Vector3 palmLocalEulerOffset;

    [Header("Camera Visibility")]
    [SerializeField] float cameraLookCheckInterval = 1f;
    [SerializeField] float cameraLookMaxAngle = 25f;
    [SerializeField] float deactivateAfterNotLookedSeconds = 5f;

    [Header("Debug")]
    [SerializeField] bool debugLogs = true;
    [SerializeField] bool drawDebugGizmos;

    bool leftPalmOpen;
    bool rightPalmOpen;
    bool isSpellbookActive;
    HandSide activeHandSide;
    float activationCheckTimer;
    float cameraLookCheckTimer;
    float notLookedTimer;
    float lastPalmFacingAngle;
    float lastCameraLookAngle;

    void Awake()
    {
        if (activationRoot == null)
        {
            activationRoot = transform;
        }

        if (spellbookObject == null && transform.childCount > 0)
        {
            spellbookObject = transform.GetChild(0).gameObject;
        }

        if (lookTarget == null && spellbookObject != null)
        {
            lookTarget = spellbookObject.transform;
        }
    }

    void Start()
    {
        if (hideOnStart && spellbookObject != null)
        {
            spellbookObject.SetActive(false);
            isSpellbookActive = false;
        }
        else
        {
            isSpellbookActive = spellbookObject != null && spellbookObject.activeSelf;
        }
    }

    void Update()
    {
        if (isSpellbookActive)
        {
            if (followActivePalm)
            {
                FollowActivePalm();
            }

            UpdateCameraLookLifetime();
            return;
        }

        UpdatePalmOpenActivation();
    }

    public void SetLeftPalmOpen(bool open)
    {
        SetPalmOpen(HandSide.Left, open);
    }

    public void SetRightPalmOpen(bool open)
    {
        SetPalmOpen(HandSide.Right, open);
    }

    public void OnLeftPalmOpen()
    {
        SetLeftPalmOpen(true);
    }

    public void OnLeftPalmNotOpen()
    {
        SetLeftPalmOpen(false);
    }

    public void OnRightPalmOpen()
    {
        SetRightPalmOpen(true);
    }

    public void OnRightPalmNotOpen()
    {
        SetRightPalmOpen(false);
    }

    public void OnLeftPalmOpenEnter()
    {
        OnLeftPalmOpen();
    }

    public void OnLeftPalmOpenExit()
    {
        OnLeftPalmNotOpen();
    }

    public void OnRightPalmOpenEnter()
    {
        OnRightPalmOpen();
    }

    public void OnRightPalmOpenExit()
    {
        OnRightPalmNotOpen();
    }

    public void DeactivateSpellbook()
    {
        if (spellbookObject != null)
        {
            spellbookObject.SetActive(false);
        }

        isSpellbookActive = false;
        notLookedTimer = 0f;
        cameraLookCheckTimer = 0f;

        if (debugLogs)
        {
            Debug.Log("[SpellbookActiveStateController] Spellbook deactivated.", this);
        }
    }

    void SetPalmOpen(HandSide side, bool open)
    {
        if (side == HandSide.Left)
        {
            leftPalmOpen = open;
        }
        else
        {
            rightPalmOpen = open;
        }

        if (debugLogs)
        {
            Debug.Log($"[SpellbookActiveStateController] {side} palm open={open}.", this);
        }

        if (!open && deactivateWhenPalmNotOpen && isSpellbookActive && activeHandSide == side)
        {
            DeactivateSpellbook();
        }
    }

    void UpdatePalmOpenActivation()
    {
        activationCheckTimer += Time.deltaTime;
        if (activationCheckTimer < Mathf.Max(0.01f, activationCheckInterval))
        {
            return;
        }

        activationCheckTimer = 0f;

        if (leftPalmOpen && TryActivateFromPalm(HandSide.Left))
        {
            return;
        }

        if (rightPalmOpen)
        {
            TryActivateFromPalm(HandSide.Right);
        }
    }

    bool IsLocalPlayer
    {
        get
        {
            if (leftHandInput != null && leftHandInput.Object != null)
                return leftHandInput.Object.HasInputAuthority;
            if (rightHandInput != null && rightHandInput.Object != null)
                return rightHandInput.Object.HasInputAuthority;
            return true;
        }
    }

    bool TryActivateFromPalm(HandSide side)
    {
        if (!IsLocalPlayer)
            return false;

        Transform palm = GetPalm(side);
        Camera cam = GetMainCamera();
        if (palm == null || cam == null || spellbookObject == null)
        {
            return false;
        }

        if (!IsPalmFacingCamera(palm, cam, out lastPalmFacingAngle))
        {
            if (debugLogs)
            {
                Debug.Log($"[SpellbookActiveStateController] {side} palm ignored. palmToCameraAngle={lastPalmFacingAngle:F1}, max={palmFacingCameraMaxAngle:F1}.", this);
            }

            return false;
        }

        activeHandSide = side;
        ApplyPalmPose(palm);
        spellbookObject.SetActive(true);
        isSpellbookActive = true;
        cameraLookCheckTimer = 0f;
        notLookedTimer = 0f;

        NPCCharacter.RaiseDialogueAdvance("BookOpened");

        if (debugLogs)
        {
            Debug.Log($"[SpellbookActiveStateController] Spellbook activated from {side} palm. palmToCameraAngle={lastPalmFacingAngle:F1}.", this);
        }

        return true;
    }

    void ApplyPalmPose(Transform palm)
    {
        Quaternion rotation = palm.rotation * Quaternion.Euler(palmLocalEulerOffset);
        Vector3 position = palm.TransformPoint(palmLocalPositionOffset);
        activationRoot.SetPositionAndRotation(position, rotation);
    }

    void FollowActivePalm()
    {
        Transform palm = GetPalm(activeHandSide);
        if (palm != null)
        {
            ApplyPalmPose(palm);
        }
    }

    bool IsPalmFacingCamera(Transform palm, Camera cam, out float angle)
    {
        Vector3 palmAxis = useNegativePalmYAxis ? -palm.up : palm.up;
        Vector3 toCamera = cam.transform.position - palm.position;
        if (toCamera.sqrMagnitude < 0.000001f)
        {
            angle = 180f;
            return false;
        }

        angle = Vector3.Angle(palmAxis, toCamera.normalized);
        return angle <= palmFacingCameraMaxAngle;
    }

    void UpdateCameraLookLifetime()
    {
        cameraLookCheckTimer += Time.deltaTime;
        float interval = Mathf.Max(0.1f, cameraLookCheckInterval);
        if (cameraLookCheckTimer < interval)
        {
            return;
        }

        cameraLookCheckTimer = 0f;

        if (IsMainCameraLookingAtBook(out lastCameraLookAngle))
        {
            notLookedTimer = 0f;

            if (debugLogs)
            {
                Debug.Log($"[SpellbookActiveStateController] Camera is looking at spellbook. angle={lastCameraLookAngle:F1}. Lifetime reset.", this);
            }

            return;
        }

        notLookedTimer += interval;

        if (debugLogs)
        {
            Debug.Log($"[SpellbookActiveStateController] Camera is not looking at spellbook. angle={lastCameraLookAngle:F1}, timer={notLookedTimer:F1}/{deactivateAfterNotLookedSeconds:F1}.", this);
        }

        if (notLookedTimer >= deactivateAfterNotLookedSeconds)
        {
            DeactivateSpellbook();
        }
    }

    bool IsMainCameraLookingAtBook(out float angle)
    {
        angle = 180f;

        Camera cam = GetMainCamera();
        Transform target = lookTarget != null ? lookTarget : activationRoot;
        if (cam == null || target == null)
        {
            return false;
        }

        Vector3 toBook = target.position - cam.transform.position;
        if (toBook.sqrMagnitude < 0.000001f)
        {
            return true;
        }

        angle = Vector3.Angle(cam.transform.forward, toBook.normalized);
        return angle <= cameraLookMaxAngle;
    }

    Transform GetPalm(HandSide side)
    {
        if (side == HandSide.Left)
        {
            if (leftPalmOverride != null)
            {
                return leftPalmOverride;
            }

            return leftHandInput != null ? leftHandInput.GetJointPosition(HandJoint.Palm) : null;
        }

        if (rightPalmOverride != null)
        {
            return rightPalmOverride;
        }

        return rightHandInput != null ? rightHandInput.GetJointPosition(HandJoint.Palm) : null;
    }

    Camera GetMainCamera()
    {
        Camera sceneMainCamera = Camera.main;
        return sceneMainCamera != null ? sceneMainCamera : mainCamera;
    }

    void OnDrawGizmosSelected()
    {
        if (!drawDebugGizmos)
        {
            return;
        }

        Transform target = lookTarget != null ? lookTarget : activationRoot;
        Camera cam = GetMainCamera();
        if (cam != null && target != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(cam.transform.position, target.position);
            Gizmos.DrawWireSphere(target.position, 0.04f);
        }

        DrawPalmGizmo(HandSide.Left);
        DrawPalmGizmo(HandSide.Right);
    }

    void DrawPalmGizmo(HandSide side)
    {
        Transform palm = GetPalm(side);
        if (palm == null)
        {
            return;
        }

        Vector3 axis = useNegativePalmYAxis ? -palm.up : palm.up;
        Gizmos.color = side == HandSide.Left ? Color.blue : Color.red;
        Gizmos.DrawRay(palm.position, axis * 0.15f);
        Gizmos.DrawWireSphere(palm.position, 0.025f);
    }
}

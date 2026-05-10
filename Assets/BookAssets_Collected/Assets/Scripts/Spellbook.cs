using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class Spellbook : MonoBehaviour
{
    enum PageTurnState
    {
        Idle,
        Dragging,
        AutoTurning
    }

    enum PageTurnDirection
    {
        None,
        ForwardFromRight,
        BackwardFromLeft
    }

    enum BookEdge
    {
        Left,
        Right
    }

    struct HandSample
    {
        public bool valid;
        public HandSide side;
        public Transform indexTip;
        public Vector3 indexPosition;
        public bool isPinching;
    }

    static readonly string[] pageTextureProperties =
    {
        "_Albedo_Map",
        "_BaseMap",
        "_MainTex"
    };

    [Header("Page Renderers")]
    [SerializeField] MeshRenderer page1;
    [SerializeField] SkinnedMeshRenderer page2;
    [SerializeField] SkinnedMeshRenderer page3;
    [SerializeField] MeshRenderer page4;

    [Header("Page Content")]
    [SerializeField] GameObject newPageEffect;
    [SerializeField] List<Texture> spellbookStartPages;
    [SerializeField] SpellbookProgress progressObject;
    [SerializeField] bool initializeWithStartPagesOnStart = true;

    [Header("VR Page Turn Anchors")]
    [SerializeField] Transform leftEdgeAnchor;
    [SerializeField] Transform rightEdgeAnchor;
    [SerializeField] Transform spineAnchor;
    [SerializeField] Transform planeNormalAnchor;
    [SerializeField] float edgeTriggerRange = 0.08f;
    [SerializeField] float completeThreshold = 0.5f;

    [Header("Hand Input")]
    [SerializeField] HandInput leftHandInput;
    [SerializeField] HandInput rightHandInput;
    [SerializeField] Transform leftIndexTipOverride;
    [SerializeField] Transform rightIndexTipOverride;
    [SerializeField] Transform leftThumbTip;
    [SerializeField] Transform rightThumbTip;
    [SerializeField] bool detectPinchByThumbDistance = true;
    [SerializeField] float pinchEnterDistance = 0.025f;
    [SerializeField] float pinchExitDistance = 0.04f;

    [Header("Keyboard Debug")]
    [SerializeField] bool enableKeyboardDebug = true;
    [SerializeField] KeyCode forwardPageKey = KeyCode.A;
    [SerializeField] KeyCode backwardPageKey = KeyCode.D;
    [SerializeField] KeyCode resetBookKey = KeyCode.B;

    [Header("Animation")]
    [SerializeField] float pageTurnSmoothSpeed = 10f;
    [SerializeField] float autoTurnSpeed = 2.5f;
    [Tooltip("Maps raw finger angle progress to page animation progress. X is hand progress, Y is page progress.")]
    [SerializeField] AnimationCurve handProgressToPageProgressCurve = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 1f),
        new Keyframe(0.5f, 0.5f, 1f, 0.333f),
        new Keyframe(0.8f, 0.6f, 0.333f, 2f),
        new Keyframe(1f, 1f, 2f, 0f));

    [Header("Debug")]
    [SerializeField] bool debugLogs = true;
    [SerializeField] bool drawDebugGizmos = true;
    [SerializeField] bool createDebugFingerPoint;

    [ColorUsage(true, true)]
    Color emissionColor = Color.white;
    [SerializeField] float emissionTime = 1;

    static readonly List<Texture> emptyTextures = new List<Texture>();

    float flipPageProgress;
    int visibleLookup;
    float contLookup;
    float targetPage;
    float emissionTimeRemaining;

    PageTurnState turnState = PageTurnState.Idle;
    PageTurnDirection turnDirection = PageTurnDirection.None;
    HandSide activeHandSide;
    int dragStartLookup;
    float dragProgress;
    float pageDragProgress;
    float dragCurrentAngle;
    float dragMaxAngle = 1f;

    bool externalLeftPinching;
    bool externalRightPinching;
    bool externalAnyPinching;
    bool leftDistancePinching;
    bool rightDistancePinching;
    bool warnedMissingPageTurnAnchors;
    bool warnedMissingHandInputSources;

    Transform debugFingerPoint;

    public List<Texture> spellPageTextures
    {
        get
        {
            if (progressObject == null || progressObject.spellTextures == null)
            {
                return emptyTextures;
            }

            return progressObject.spellTextures;
        }
    }

    void Start()
    {
        InitializeProgressPages();
        LogState("Start");
        UpdateMaterialScales();
        ApplyPageVisuals();
    }

    void Update()
    {
        int nLookups = Mathf.CeilToInt(spellPageTextures.Count / 2f);
        int maxLookup = Mathf.Max(0, nLookups - 1);

        UpdatePageTurnInput(maxLookup);
        AdvancePageTurn(maxLookup);
        ApplyPageVisuals();
        UpdateEmission();
    }

    void UpdatePageTurnInput(int maxLookup)
    {
        switch (turnState)
        {
            case PageTurnState.Idle:
                if (enableKeyboardDebug)
                {
                    HandleKeyboardDebug(maxLookup);
                }
                TryBeginVrDrag(maxLookup);
                break;

            case PageTurnState.Dragging:
                UpdateVrDrag(maxLookup);
                break;
        }
    }

    void HandleKeyboardDebug(int maxLookup)
    {
        if (GetKeyDown(resetBookKey))
        {
            ResetToStartPages();
            return;
        }

        if (GetKeyDown(forwardPageKey))
        {
            TurnPageByKeyboard(1, maxLookup, "forward");
        }

        if (GetKeyDown(backwardPageKey))
        {
            TurnPageByKeyboard(-1, maxLookup, "backward");
        }
    }

    void TurnPageByKeyboard(int direction, int maxLookup, string label)
    {
        int oldTarget = Mathf.RoundToInt(targetPage);
        int newTarget = Mathf.Clamp(oldTarget + direction, 0, maxLookup);
        targetPage = newTarget;
        turnState = PageTurnState.AutoTurning;

        if (maxLookup == 0)
        {
            Debug.LogWarning($"[Spellbook] {label} key pressed, but there is only one page spread. textureCount={spellPageTextures.Count}, nLookups={maxLookup + 1}", this);
            return;
        }

        Debug.Log($"[Spellbook] {label} key pressed. oldTarget={oldTarget}, newTarget={newTarget}, maxLookup={maxLookup}, textureCount={spellPageTextures.Count}", this);
    }

    void TryBeginVrDrag(int maxLookup)
    {
        if (!HasRequiredPageTurnAnchors())
        {
            return;
        }

        HandSample bestSample;
        BookEdge bestEdge;
        float bestDistance;
        if (!TryGetBestPinchingHandNearEdge(out bestSample, out bestEdge, out bestDistance))
        {
            return;
        }

        int currentLookup = Mathf.Clamp(Mathf.RoundToInt(contLookup), 0, maxLookup);
        if (bestEdge == BookEdge.Right)
        {
            if (currentLookup >= maxLookup)
            {
                Debug.LogWarning($"[Spellbook] Pinch near right edge ignored. Already at last spread. current={currentLookup}, max={maxLookup}", this);
                return;
            }

            BeginDrag(bestSample, PageTurnDirection.ForwardFromRight, currentLookup, bestDistance);
        }
        else
        {
            if (currentLookup <= 0)
            {
                Debug.LogWarning($"[Spellbook] Pinch near left edge ignored. Already at first spread. current={currentLookup}", this);
                return;
            }

            BeginDrag(bestSample, PageTurnDirection.BackwardFromLeft, currentLookup, bestDistance);
        }
    }

    void BeginDrag(HandSample sample, PageTurnDirection direction, int currentLookup, float edgeDistance)
    {
        turnState = PageTurnState.Dragging;
        turnDirection = direction;
        activeHandSide = sample.side;
        dragStartLookup = currentLookup;
        dragProgress = 0;
        pageDragProgress = 0;
        dragCurrentAngle = 0;
        dragMaxAngle = 1f;
        targetPage = currentLookup;
        contLookup = currentLookup;

        UpdateDebugFingerPoint(ProjectFingerToBookPlane(sample.indexPosition));
        Debug.Log($"[Spellbook] Begin VR drag. hand={activeHandSide}, direction={turnDirection}, startLookup={dragStartLookup}, edgeDistance={edgeDistance:F3}", this);
    }

    void UpdateVrDrag(int maxLookup)
    {
        HandSample sample;
        if (!TryGetHandSample(activeHandSide, out sample) || !sample.isPinching)
        {
            FinishDrag(maxLookup);
            return;
        }

        Vector3 projectedFinger = ProjectFingerToBookPlane(sample.indexPosition);
        UpdateDebugFingerPoint(projectedFinger);

        dragProgress = CalculateDragProgress(projectedFinger);
        pageDragProgress = EvaluateHandProgressCurve(dragProgress);
        int directionSign = turnDirection == PageTurnDirection.ForwardFromRight ? 1 : -1;
        contLookup = Mathf.Clamp(dragStartLookup + directionSign * pageDragProgress, 0, maxLookup);
        targetPage = contLookup;
    }

    void FinishDrag(int maxLookup)
    {
        int directionSign = turnDirection == PageTurnDirection.ForwardFromRight ? 1 : -1;
        int completedLookup = Mathf.Clamp(dragStartLookup + directionSign, 0, maxLookup);
        int canceledLookup = Mathf.Clamp(dragStartLookup, 0, maxLookup);
        bool shouldComplete = pageDragProgress >= completeThreshold;

        targetPage = shouldComplete ? completedLookup : canceledLookup;
        turnState = PageTurnState.AutoTurning;

        Debug.Log($"[Spellbook] End VR drag. direction={turnDirection}, handProgress={dragProgress:F2}, pageProgress={pageDragProgress:F2}, angle={dragCurrentAngle:F1}/{dragMaxAngle:F1}, threshold={completeThreshold:F2}, targetPage={targetPage}", this);
        DestroyDebugFingerPoint();
    }

    void AdvancePageTurn(int maxLookup)
    {
        targetPage = Mathf.Clamp(targetPage, 0, maxLookup);

        if (turnState == PageTurnState.Dragging)
        {
            UpdateLookupFields();
            return;
        }

        if (turnState == PageTurnState.AutoTurning)
        {
            contLookup = Mathf.MoveTowards(contLookup, targetPage, autoTurnSpeed * Time.deltaTime);
            if (Mathf.Abs(contLookup - targetPage) < 0.001f)
            {
                contLookup = targetPage;
                turnState = PageTurnState.Idle;
                turnDirection = PageTurnDirection.None;
                dragProgress = 0;
                pageDragProgress = 0;
                dragCurrentAngle = 0;
                dragMaxAngle = 1f;
                Debug.Log($"[Spellbook] Auto turn finished. currentLookup={contLookup:F2}", this);
            }
        }
        else
        {
            contLookup = Mathf.Lerp(contLookup, targetPage, Time.deltaTime * pageTurnSmoothSpeed);
            if (Mathf.Abs(contLookup - targetPage) < 0.01f)
            {
                contLookup = targetPage;
            }
        }

        UpdateLookupFields();
    }

    void UpdateLookupFields()
    {
        visibleLookup = Mathf.FloorToInt(contLookup);
        flipPageProgress = contLookup % 1;
        if (flipPageProgress < 0.001f || flipPageProgress > 0.999f)
        {
            flipPageProgress = 0;
        }
    }

    float CalculateDragProgress(Vector3 projectedFinger)
    {
        Vector3 center = spineAnchor.position;
        Vector3 start = turnDirection == PageTurnDirection.ForwardFromRight ? rightEdgeAnchor.position : leftEdgeAnchor.position;
        Vector3 end = turnDirection == PageTurnDirection.ForwardFromRight ? leftEdgeAnchor.position : rightEdgeAnchor.position;
        Vector3 startVector = Vector3.ProjectOnPlane(start - center, GetBookPlaneNormal());
        Vector3 endVector = Vector3.ProjectOnPlane(end - center, GetBookPlaneNormal());
        Vector3 currentVector = Vector3.ProjectOnPlane(projectedFinger - center, GetBookPlaneNormal());

        if (startVector.sqrMagnitude < 0.000001f || endVector.sqrMagnitude < 0.000001f || currentVector.sqrMagnitude < 0.000001f)
        {
            return 0;
        }

        float maxAngle = Mathf.Max(1f, Vector3.Angle(startVector, endVector));
        float currentAngle = Vector3.Angle(startVector, currentVector);
        float progress = Mathf.Clamp01(currentAngle / maxAngle);
        float mappedProgress = EvaluateHandProgressCurve(progress);

        dragCurrentAngle = currentAngle;
        dragMaxAngle = maxAngle;

        if (debugLogs)
        {
            Debug.Log($"[Spellbook] Drag handProgress={progress:F2}, pageProgress={mappedProgress:F2}, angle={currentAngle:F1}/{maxAngle:F1}, threshold={completeThreshold:F2}, direction={turnDirection}", this);
        }

        return progress;
    }

    float EvaluateHandProgressCurve(float handProgress)
    {
        handProgress = Mathf.Clamp01(handProgress);
        if (handProgressToPageProgressCurve == null || handProgressToPageProgressCurve.length == 0)
        {
            return handProgress;
        }

        return Mathf.Clamp01(handProgressToPageProgressCurve.Evaluate(handProgress));
    }

    Vector3 ProjectFingerToBookPlane(Vector3 fingerWorldPosition)
    {
        Vector3 normal = GetBookPlaneNormal();
        Vector3 planePoint = spineAnchor.position;
        float distance = Vector3.Dot(fingerWorldPosition - planePoint, normal);
        return fingerWorldPosition - normal * distance;
    }

    Vector3 GetBookPlaneNormal()
    {
        if (planeNormalAnchor != null && spineAnchor != null)
        {
            Vector3 normal = planeNormalAnchor.position - spineAnchor.position;
            if (normal.sqrMagnitude > 0.000001f)
            {
                return normal.normalized;
            }
        }

        if (spineAnchor != null)
        {
            return spineAnchor.up;
        }

        return transform.up;
    }

    bool HasRequiredPageTurnAnchors()
    {
        bool hasAnchors = leftEdgeAnchor != null && rightEdgeAnchor != null && spineAnchor != null;
        if (hasAnchors)
        {
            warnedMissingPageTurnAnchors = false;
        }
        else if (!warnedMissingPageTurnAnchors && debugLogs)
        {
            warnedMissingPageTurnAnchors = true;
            Debug.LogWarning("[Spellbook] VR page turn anchors are not fully assigned. Assign A(left), B(right), C(spine), and optionally N(normal).", this);
        }

        return hasAnchors;
    }

    bool TryGetBestPinchingHandNearEdge(out HandSample bestSample, out BookEdge bestEdge, out float bestDistance)
    {
        bestSample = default;
        bestEdge = BookEdge.Right;
        bestDistance = float.MaxValue;

        HandSample leftSample;
        HandSample rightSample;
        EvaluateHandCandidate(HandSide.Left, out leftSample, ref bestSample, ref bestEdge, ref bestDistance);
        EvaluateHandCandidate(HandSide.Right, out rightSample, ref bestSample, ref bestEdge, ref bestDistance);

        if (leftSample.valid || rightSample.valid)
        {
            warnedMissingHandInputSources = false;
        }
        else if (!warnedMissingHandInputSources && debugLogs)
        {
            warnedMissingHandInputSources = true;
            Debug.LogWarning("[Spellbook] VR page turn has anchors, but no IndexTip source is assigned. Assign HandInput or IndexTip Override for at least one hand.", this);
        }

        return bestSample.valid && bestDistance <= edgeTriggerRange;
    }

    void EvaluateHandCandidate(HandSide side, out HandSample sample, ref HandSample bestSample, ref BookEdge bestEdge, ref float bestDistance)
    {
        if (!TryGetHandSample(side, out sample) || !sample.isPinching)
        {
            return;
        }

        float leftDistance = Vector3.Distance(sample.indexPosition, leftEdgeAnchor.position);
        float rightDistance = Vector3.Distance(sample.indexPosition, rightEdgeAnchor.position);
        float candidateDistance = Mathf.Min(leftDistance, rightDistance);
        if (candidateDistance < bestDistance)
        {
            bestSample = sample;
            bestEdge = leftDistance <= rightDistance ? BookEdge.Left : BookEdge.Right;
            bestDistance = candidateDistance;
        }
    }

    bool TryGetHandSample(HandSide side, out HandSample sample)
    {
        sample = new HandSample { side = side };

        Transform indexTip = GetIndexTip(side);
        if (indexTip == null)
        {
            return false;
        }

        sample.valid = true;
        sample.indexTip = indexTip;
        sample.indexPosition = indexTip.position;
        sample.isPinching = IsPinching(side, indexTip);
        return true;
    }

    Transform GetIndexTip(HandSide side)
    {
        if (side == HandSide.Left)
        {
            if (leftIndexTipOverride != null)
            {
                return leftIndexTipOverride;
            }

            return leftHandInput != null ? leftHandInput.GetJointPosition(HandJoint.IndexTip) : null;
        }

        if (rightIndexTipOverride != null)
        {
            return rightIndexTipOverride;
        }

        return rightHandInput != null ? rightHandInput.GetJointPosition(HandJoint.IndexTip) : null;
    }

    bool IsPinching(HandSide side, Transform indexTip)
    {
        bool externalPinching = externalAnyPinching || (side == HandSide.Left ? externalLeftPinching : externalRightPinching);
        if (externalPinching)
        {
            return true;
        }

        if (!detectPinchByThumbDistance)
        {
            return false;
        }

        Transform thumbTip = side == HandSide.Left ? leftThumbTip : rightThumbTip;
        if (thumbTip == null)
        {
            return false;
        }

        float distance = Vector3.Distance(indexTip.position, thumbTip.position);
        if (side == HandSide.Left)
        {
            leftDistancePinching = UpdatePinchHysteresis(leftDistancePinching, distance);
            return leftDistancePinching;
        }

        rightDistancePinching = UpdatePinchHysteresis(rightDistancePinching, distance);
        return rightDistancePinching;
    }

    bool UpdatePinchHysteresis(bool wasPinching, float distance)
    {
        if (wasPinching)
        {
            return distance <= pinchExitDistance;
        }

        return distance <= pinchEnterDistance;
    }

    public void SetPinchActive(bool active)
    {
        externalAnyPinching = active;
    }

    public void SetLeftPinchActive(bool active)
    {
        externalLeftPinching = active;
    }

    public void SetRightPinchActive(bool active)
    {
        externalRightPinching = active;
    }

    public void OnLeftPinchEnter()
    {
        SetLeftPinchActive(true);
    }

    public void OnLeftPinchExit()
    {
        SetLeftPinchActive(false);
    }

    public void OnRightPinchEnter()
    {
        SetRightPinchActive(true);
    }

    public void OnRightPinchExit()
    {
        SetRightPinchActive(false);
    }

    void UpdateMaterialScales()
    {
        SetPageTextureScale(page1, new Vector2(1, 1));
        SetPageTextureScale(page2, new Vector2(-1, 1));
        SetPageTextureScale(page3, new Vector2(1, 1));
        SetPageTextureScale(page4, new Vector2(-1, 1));
    }

    void ApplyPageVisuals()
    {
        UpdatePageTextures();
        UpdatePageBlendShapes();
    }

    void UpdatePageTextures()
    {
        Texture tex1 = spellPageTextures.Count > visibleLookup * 2 ? spellPageTextures[visibleLookup * 2] : null;
        Texture tex2 = spellPageTextures.Count > visibleLookup * 2 + 1 ? spellPageTextures[visibleLookup * 2 + 1] : null;
        Texture tex3 = spellPageTextures.Count > visibleLookup * 2 + 2 ? spellPageTextures[visibleLookup * 2 + 2] : null;
        Texture tex4 = spellPageTextures.Count > visibleLookup * 2 + 3 ? spellPageTextures[visibleLookup * 2 + 3] : null;
        if (flipPageProgress == 0)
        {
            SetPageTexture(page1, tex1, "page1");
            SetPageTexture(page4, tex2, "page4");
            page2.gameObject.SetActive(false);
            page3.gameObject.SetActive(false);
        }
        else
        {
            page2.gameObject.SetActive(true);
            page3.gameObject.SetActive(true);
            SetPageTexture(page1, tex1, "page1");
            SetPageTexture(page2, tex2, "page2");
            SetPageTexture(page3, tex3, "page3");
            SetPageTexture(page4, tex4, "page4");
        }
    }

    void UpdatePageBlendShapes()
    {
        var sinFlip = Mathf.Sin((1 - flipPageProgress) * Mathf.PI / 2);
        var blendValue = sinFlip * sinFlip;
        if (page2 && page3)
        {
            page2.SetBlendShapeWeight(0, blendValue * 100);
            page2.SetBlendShapeWeight(1, Mathf.Sin(blendValue * Mathf.PI) * 100);
            page3.SetBlendShapeWeight(0, blendValue * 100);
            page3.SetBlendShapeWeight(1, Mathf.Sin(blendValue * Mathf.PI) * 100);
        }
    }

    void SetPageTexture(Renderer pageRenderer, Texture texture, string pageName)
    {
        if (pageRenderer == null)
        {
            Debug.LogWarning($"[Spellbook] {pageName} renderer is not assigned.", this);
            return;
        }

        Material material = pageRenderer.material;
        Texture previousTexture = GetCurrentPageTexture(material);
        material.mainTexture = texture;
        foreach (string propertyName in pageTextureProperties)
        {
            if (material.HasProperty(propertyName))
            {
                material.SetTexture(propertyName, texture);
            }
        }

        EnsureVisibleMaterialColor(material);

        if (debugLogs && texture != null && previousTexture != texture)
        {
            Debug.Log($"[Spellbook] Set {pageName} texture to {texture.name}. shader={material.shader.name}", this);
        }
    }

    void SetPageTextureScale(Renderer pageRenderer, Vector2 scale)
    {
        if (pageRenderer == null)
        {
            return;
        }

        Material material = pageRenderer.material;
        material.mainTextureScale = scale;
        foreach (string propertyName in pageTextureProperties)
        {
            if (material.HasProperty(propertyName))
            {
                material.SetTextureScale(propertyName, scale);
            }
        }
    }

    Texture GetCurrentPageTexture(Material material)
    {
        foreach (string propertyName in pageTextureProperties)
        {
            if (material.HasProperty(propertyName))
            {
                return material.GetTexture(propertyName);
            }
        }

        return material.mainTexture;
    }

    void EnsureVisibleMaterialColor(Material material)
    {
        if (material.HasProperty("_BaseColor"))
        {
            Color color = material.GetColor("_BaseColor");
            if (color.a <= 0.001f)
            {
                color.a = 1f;
                material.SetColor("_BaseColor", color);
            }
        }

        if (material.HasProperty("_Color"))
        {
            Color color = material.GetColor("_Color");
            if (color.a <= 0.001f)
            {
                color.a = 1f;
                material.SetColor("_Color", color);
            }
        }
    }

    void InitializeProgressPages()
    {
        if (!EnsureProgressList("InitializeProgressPages"))
        {
            return;
        }

        if (initializeWithStartPagesOnStart && spellbookStartPages != null && spellbookStartPages.Count > 0)
        {
            progressObject.spellTextures.Clear();
            progressObject.spellTextures.AddRange(spellbookStartPages);
            targetPage = 0;
            contLookup = 0;
            visibleLookup = 0;
            flipPageProgress = 0;
            Debug.Log($"[Spellbook] Initialized progress pages from start pages. startPages={spellbookStartPages.Count}", this);
        }
    }

    bool EnsureProgressList(string context)
    {
        if (progressObject == null)
        {
            Debug.LogWarning($"[Spellbook] {context}: progressObject is not assigned, book pages cannot update.", this);
            return false;
        }

        if (progressObject.spellTextures == null)
        {
            progressObject.spellTextures = new List<Texture>();
            Debug.Log($"[Spellbook] {context}: created missing progressObject.spellTextures list.", this);
        }

        return true;
    }

    public void AddPage(Texture texture, Color color)
    {
        if (!EnsureProgressList("AddPage"))
        {
            return;
        }

        if (texture != null && !progressObject.spellTextures.Contains(texture))
        {
            progressObject.spellTextures.Add(texture);
            int nLookups = Mathf.CeilToInt(spellPageTextures.Count / 2f);
            targetPage = nLookups - 1;
            turnState = PageTurnState.AutoTurning;
            Debug.Log($"[Spellbook] AddPage texture={texture.name}, totalTextures={spellPageTextures.Count}, targetPage={targetPage}", this);
            TriggerEffect(color);
        }
    }

    void TriggerEffect(Color color)
    {
        if (newPageEffect)
        {
            var eff = Instantiate(newPageEffect, transform.position + transform.up * 0.05f, Quaternion.Euler(transform.rotation.eulerAngles + newPageEffect.transform.rotation.eulerAngles));
            eff.transform.parent = transform;
            emissionTimeRemaining = emissionTime;
            var main = eff.GetComponent<ParticleSystem>().main;
            main.startColor = color;
            eff.GetComponentInChildren<Light>().color = color;
            emissionColor = color * 3f;
        }
    }

    void UpdateEmission()
    {
        float emissionMultiplier = Mathf.Clamp(emissionTimeRemaining, 0, 1);
        page1.material.SetColor("_EmissionColor", emissionColor * emissionMultiplier);
        page2.material.SetColor("_EmissionColor", emissionColor * emissionMultiplier);
        page3.material.SetColor("_EmissionColor", emissionColor * emissionMultiplier);
        page4.material.SetColor("_EmissionColor", emissionColor * emissionMultiplier);
        emissionTimeRemaining = Mathf.MoveTowards(emissionTimeRemaining, 0, Time.deltaTime);
    }

    void ResetToStartPages()
    {
        if (!EnsureProgressList("ResetToStartPages"))
        {
            return;
        }

        progressObject.spellTextures.Clear();
        if (spellbookStartPages != null)
        {
            progressObject.spellTextures.AddRange(spellbookStartPages);
        }

        targetPage = 0;
        contLookup = 0;
        visibleLookup = 0;
        flipPageProgress = 0;
        turnState = PageTurnState.Idle;
        turnDirection = PageTurnDirection.None;
        Debug.Log($"[Spellbook] Reset with {spellPageTextures.Count} start page textures.", this);
        TriggerEffect(Color.red);
    }

    bool GetKeyDown(KeyCode key)
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (key == KeyCode.A)
            {
                return keyboard.aKey.wasPressedThisFrame;
            }

            if (key == KeyCode.D)
            {
                return keyboard.dKey.wasPressedThisFrame;
            }

            if (key == KeyCode.B)
            {
                return keyboard.bKey.wasPressedThisFrame;
            }
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(key);
#else
        return false;
#endif
    }

    void UpdateDebugFingerPoint(Vector3 position)
    {
        if (!createDebugFingerPoint)
        {
            return;
        }

        if (debugFingerPoint == null)
        {
            debugFingerPoint = new GameObject("Spellbook_Temporary_E").transform;
        }

        debugFingerPoint.position = position;
    }

    void DestroyDebugFingerPoint()
    {
        if (debugFingerPoint == null)
        {
            return;
        }

        Destroy(debugFingerPoint.gameObject);
        debugFingerPoint = null;
    }

    void LogState(string context)
    {
        if (!debugLogs)
        {
            return;
        }

        int textureCount = spellPageTextures.Count;
        int nLookups = Mathf.CeilToInt(textureCount / 2f);
        int curveKeys = handProgressToPageProgressCurve != null ? handProgressToPageProgressCurve.length : 0;
        Debug.Log($"[Spellbook] {context}: enabled={enabled}, active={gameObject.activeInHierarchy}, input={GetInputBackendName()}, progressObject={(progressObject ? progressObject.name : "null")}, textureCount={textureCount}, startPages={(spellbookStartPages != null ? spellbookStartPages.Count : 0)}, nLookups={nLookups}, maxLookup={Mathf.Max(0, nLookups - 1)}, anchors=A:{leftEdgeAnchor != null}, B:{rightEdgeAnchor != null}, C:{spineAnchor != null}, N:{planeNormalAnchor != null}, hands=L:{leftHandInput != null || leftIndexTipOverride != null}, R:{rightHandInput != null || rightIndexTipOverride != null}, completeThreshold={completeThreshold:F2}, curveKeys={curveKeys}, forwardKey={forwardPageKey}, backwardKey={backwardPageKey}", this);
    }

    string GetInputBackendName()
    {
#if ENABLE_INPUT_SYSTEM && ENABLE_LEGACY_INPUT_MANAGER
        return "InputSystem+Legacy";
#elif ENABLE_INPUT_SYSTEM
        return "InputSystem";
#elif ENABLE_LEGACY_INPUT_MANAGER
        return "Legacy";
#else
        return "None";
#endif
    }

    void OnDrawGizmosSelected()
    {
        if (!drawDebugGizmos)
        {
            return;
        }

        if (leftEdgeAnchor != null)
        {
            Gizmos.color = Color.blue;
            Gizmos.DrawWireSphere(leftEdgeAnchor.position, edgeTriggerRange);
        }

        if (rightEdgeAnchor != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(rightEdgeAnchor.position, edgeTriggerRange);
        }

        if (spineAnchor != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawSphere(spineAnchor.position, edgeTriggerRange * 0.25f);
        }

        if (leftEdgeAnchor != null && rightEdgeAnchor != null)
        {
            Gizmos.color = Color.white;
            Gizmos.DrawLine(leftEdgeAnchor.position, rightEdgeAnchor.position);
        }

        if (spineAnchor != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawLine(spineAnchor.position, spineAnchor.position + GetBookPlaneNormal() * edgeTriggerRange * 2f);
        }
    }
}

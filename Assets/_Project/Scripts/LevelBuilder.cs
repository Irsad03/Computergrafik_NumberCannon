using UnityEngine;

/// <summary>
/// Builds the wall of bricks from a text grid plus a list of brick TYPES.
///
/// A brick type is a prefab. Every type can be a completely different model:
/// a crate, a crystal, a book, your own Blender export. The grid only says
/// WHICH type goes where, so you design the level by typing characters.
///
/// Read the grid like a picture:
///
///     "1111111111"   -> a row of brick type 1
///     "2222..2222"   -> brick type 2, with a gap in the middle
///     "3X3X3X3X3X"   -> 3 and X mixed ('X' is a shortcut for type 1)
///
/// Character rules:
///     '.' or ' '  = empty gap
///     'X'         = the FIRST brick type (index 1)
///     '1' .. '9'  = brick type 1 .. 9, in the order of the Brick Types list
///
/// LIVE PREVIEW IN THE EDITOR:
/// This script also runs while you are NOT playing, so you can see the level
/// in the Scene view and change it without pressing Play. Those preview
/// bricks are temporary: they are never saved into the scene, they disappear
/// when you press Play, and the real bricks are built again at runtime.
/// Right-click the component header to force a rebuild.
/// </summary>
[ExecuteAlways]
public class LevelBuilder : MonoBehaviour
{
    // Name of the temporary container that holds the edit-mode preview.
    const string PreviewName = "__BrickPreview";

    [Header("Brick types")]
    [Tooltip("One entry per kind of brick. '1' in the grid = first entry, '2' = second, and so on.")]
    public BrickType[] brickTypes;

    [Tooltip("Empty GameObject that keeps the spawned bricks tidy in the Hierarchy.")]
    public Transform brickParent;

    [Header("Layout")]
    [Tooltip("One string per row of bricks. See the character rules in the script header.")]
    [TextArea(3, 10)]
    public string[] rows =
    {
        "1111111111",
        "2222..2222",
        "3333333333",
        "44.4444.44",
        "5555555555"
    };

    [Header("Spacing")]
    public float gapX = 0.1f;
    public float gapY = 0.1f;
    public float topY = 3.1f;

    /// <summary>How many bricks are still standing. The game is won at zero.</summary>
    public static int RemainingBricks;

    bool rebuildQueued;

    // =====================================================================
    //  EDIT MODE - keep the Scene view in sync with the Inspector
    // =====================================================================

    void OnEnable()
    {
        if (!Application.isPlaying)
            BuildPreview();
    }

    void OnDisable()
    {
        if (!Application.isPlaying)
            ClearPreview();
    }

    void OnValidate()
    {
#if UNITY_EDITOR
        if (Application.isPlaying || rebuildQueued)
            return;

        // Unity is still busy serializing while OnValidate runs, so we wait
        // one editor tick before rebuilding.
        rebuildQueued = true;
        UnityEditor.EditorApplication.delayCall += DelayedRebuild;
#endif
    }

#if UNITY_EDITOR
    void DelayedRebuild()
    {
        rebuildQueued = false;

        if (this == null || !isActiveAndEnabled || Application.isPlaying)
            return;

        // Skip while Unity is compiling or importing - the scene may be busy.
        if (UnityEditor.EditorApplication.isCompiling || UnityEditor.EditorApplication.isUpdating)
            return;

        BuildPreview();
        UnityEditor.SceneView.RepaintAll();
    }
#endif

    /// <summary>
    /// Rebuilds the temporary bricks you see in the Scene view.
    /// Also available from the component's context menu.
    /// </summary>
    [ContextMenu("Rebuild Brick Preview")]
    public void BuildPreview()
    {
        ClearPreview();

        if (brickTypes == null || brickTypes.Length == 0)
            return;

        GameObject container = new GameObject(PreviewName);
        SetPreviewFlags(container);
        container.transform.SetParent(BrickParentOrSelf(), false);

        SpawnBricks(container.transform, true);
    }

    void ClearPreview()
    {
        Transform parent = BrickParentOrSelf();

        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Transform child = parent.GetChild(i);
            if (child.name != PreviewName)
                continue;

            // Preview objects are never part of the saved scene, so removing
            // them immediately is safe.
            DestroyImmediate(child.gameObject);
        }
    }

    /// <summary>
    /// Marks a preview object (and everything below it) so Unity never saves
    /// it into the scene and never shows it in the Hierarchy.
    /// </summary>
    void SetPreviewFlags(GameObject go)
    {
        go.hideFlags = HideFlags.HideAndDontSave;

        foreach (Transform child in go.transform)
            SetPreviewFlags(child.gameObject);
    }

    // =====================================================================
    //  PLAY MODE - build the real bricks
    // =====================================================================

    void Start()
    {
        // ExecuteAlways also runs this component in the editor; only build
        // real bricks when the game is actually running.
        if (!Application.isPlaying)
            return;

        // Remove the editor preview, so the real bricks are the only ones.
        ClearPreview();

        RemainingBricks = 0;
        SpawnBricks(BrickParentOrSelf(), false);
    }

    // =====================================================================
    //  SHARED BUILD LOGIC
    // =====================================================================

    void SpawnBricks(Transform parent, bool preview)
    {
        if (brickTypes == null || brickTypes.Length == 0)
        {
            if (!preview)
                Debug.LogWarning("LevelBuilder: no brick types assigned, so no bricks were created.");
            return;
        }

        // The widest row decides how wide the wall is, so every row can be
        // centred around x = 0.
        int columnCount = 0;
        foreach (string row in rows)
            columnCount = Mathf.Max(columnCount, row.Length);

        if (columnCount == 0)
            return;

        // Measure the BIGGEST brick prefab, so differently sized student
        // models still fit next to each other without overlapping.
        float brickWidth = 0f;
        float brickHeight = 0f;

        foreach (BrickType type in brickTypes)
        {
            if (type == null || type.prefab == null)
                continue;

            BoxCollider collider = type.prefab.GetComponent<BoxCollider>();
            if (collider == null)
                continue;

            brickWidth = Mathf.Max(brickWidth, collider.size.x);
            brickHeight = Mathf.Max(brickHeight, collider.size.y);
        }

        if (brickWidth <= 0f) brickWidth = 1.4f;
        if (brickHeight <= 0f) brickHeight = 0.45f;

        float pitchX = brickWidth + gapX;
        float pitchY = brickHeight + gapY;

        for (int rowIndex = 0; rowIndex < rows.Length; rowIndex++)
        {
            string row = rows[rowIndex];

            for (int column = 0; column < row.Length; column++)
            {
                int typeIndex = TypeIndexFor(row[column]);

                // -1 means "nothing here".
                if (typeIndex < 0)
                    continue;

                if (typeIndex >= brickTypes.Length)
                {
                    if (!preview)
                        Debug.LogWarning("LevelBuilder: row " + rowIndex + " asks for brick type "
                            + (typeIndex + 1) + ", but only " + brickTypes.Length + " types are listed.");
                    continue;
                }

                BrickType type = brickTypes[typeIndex];
                if (type == null || type.prefab == null)
                    continue;

                // Centre this column within the grid.
                float x = (column - (columnCount - 1) * 0.5f) * pitchX;
                float y = topY - rowIndex * pitchY;

                GameObject brick = Instantiate(type.prefab, parent);
                brick.name = "Brick " + rowIndex + "-" + column + " (" + type.label + ")";
                brick.transform.position = new Vector3(x, y, 0f);

                // Copy the rules from the brick type onto this copy.
                Brick brickScript = brick.GetComponent<Brick>();
                if (brickScript != null)
                {
                    brickScript.hitPoints = type.hitPoints;
                    brickScript.points = type.points;
                }

                if (preview)
                {
                    SetPreviewFlags(brick);
                }
                else
                {
                    RemainingBricks++;
                }
            }
        }
    }

    /// <summary>
    /// Which brick type does this character mean?
    /// Returns -1 for "leave this cell empty".
    /// </summary>
    int TypeIndexFor(char cell)
    {
        if (cell == '.' || cell == ' ')
            return -1;

        // X is a shortcut for the first type, so old levels still work.
        if (cell == 'X' || cell == 'x')
            return 0;

        // '1' -> index 0, '2' -> index 1, and so on.
        if (cell >= '1' && cell <= '9')
            return cell - '1';

        return -1;
    }

    Transform BrickParentOrSelf()
    {
        return brickParent != null ? brickParent : transform;
    }

    /// <summary>Called by a brick when it is destroyed.</summary>
    public static void NotifyBrickDestroyed()
    {
        RemainingBricks--;

        if (RemainingBricks <= 0 && GameManager.Instance != null)
            GameManager.Instance.WinLevel();
    }
}

using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RoofMesh = FinaleBuilder.MemoryMesh;

/// <summary>
/// Builds a proper gabled roof with snow slopes on the main house (and a shed roof over the barn annex).
/// Under the snow: boarded gables standing on the walls, barge boards, and a wooden underside that closes the eaves.
/// Persists the meshes as assets so reloads never lose them. Lives inside HouseRoot (local coordinates).
/// </summary>
public static class RoofBuilder
{
    // World metres (HouseRoot is scaled, so local = world / scale).
    private const float X0 = -0.7f, X1 = 15.7f, Z0 = -0.6f, Z1 = 14.35f, ZMid = (Z0 + Z1) * 0.5f;
    private const float Eave = 3.42f, Rise = 3.15f, HalfSpan = (Z1 - Z0) * 0.5f;

    // Boards stand just outside the edges of the ceiling slabs (house x -0.25..15.25, z -0.25..14; barn x 7.25, z -6.5)
    // and reach down over the top of the walls (3.25), so nothing is open between wall and roof.
    private const float WestFace = -0.27f, EastFace = 15.27f, SouthFace = -0.27f, NorthFace = 14.02f;
    private const float BarnWest = 7.23f, BarnSouth = -6.52f, BoardFoot = 3.18f;

    // The barn's shed roof: its middle, and a pitch that keeps its low edge above the barn ceiling.
    private const float BarnRoofX = 11.4f, BarnRoofY = 3.866f, BarnRoofZ = -3.35f, BarnPitch = 6.1f, SlabThickness = 0.22f;

    [MenuItem("Zemheri/Build/Gabled Roof")]
    public static void Build()
    {
        if (Application.isPlaying) { Debug.LogWarning("[Zemheri] Leave play mode first."); return; }
        GameObject houseRoot = GameObject.Find("HouseRoot");
        if (houseRoot == null) return;
        Transform old = houseRoot.transform.Find("Roof");
        if (old != null) Object.DestroyImmediate(old.gameObject);

        float s = houseRoot.transform.localScale.x;

        Material wood = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Blockout_Ceiling.mat");
        Material snow = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Exterior_Snow.mat");
        Material boards = Phase3Builder.Boards();

        GameObject roof = new GameObject("Roof");
        roof.transform.SetParent(houseRoot.transform, false);

        Piece(roof.transform, "RoofWedge", BuildUnderside(), wood, s);
        Piece(roof.transform, "GableBoards", BuildGables(), boards, s);

        // Snow blankets resting properly ON BOTH GABLE SLOPES (peaked at ridge zMid, sloping down to eaves!)
        // In Unity left-handed coords around +X: +angle pitches +Z DOWN and -Z UP.
        // Therefore:
        //   South slope (side = -1, z < zMid) must go UP toward +Z (ridge) -> -angle!
        //   North slope (side = +1, z > zMid) must go DOWN toward +Z (north eave) -> +angle!
        float slope = Mathf.Sqrt(HalfSpan * HalfSpan + Rise * Rise);
        float angle = Mathf.Atan2(Rise, HalfSpan) * Mathf.Rad2Deg;
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject sl = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sl.name = side < 0 ? "SnowSouth" : "SnowNorth";
            Object.DestroyImmediate(sl.GetComponent<Collider>());
            sl.transform.SetParent(roof.transform, false);
            Vector3 center = new Vector3((X0 + X1) * 0.5f, Eave + Rise * 0.5f + 0.11f, ZMid + side * HalfSpan * 0.5f) / s;
            sl.transform.localPosition = center;
            sl.transform.localRotation = Quaternion.Euler(side < 0 ? -angle : angle, 0f, 0f);
            sl.transform.localScale = new Vector3((X1 - X0) + 0.2f, SlabThickness, slope + 0.25f) / s;
            sl.GetComponent<MeshRenderer>().sharedMaterial = snow;
        }

        // Sloped snow-covered shed roof over the Barn Annex (world X: 7.2..15.6, Z: -6.9..0.2)
        GameObject barnRoof = GameObject.CreatePrimitive(PrimitiveType.Cube);
        barnRoof.name = "BarnRoofSnow";
        Object.DestroyImmediate(barnRoof.GetComponent<Collider>());
        barnRoof.transform.SetParent(roof.transform, false);
        barnRoof.transform.localPosition = new Vector3(BarnRoofX, BarnRoofY, BarnRoofZ) / s;
        barnRoof.transform.localRotation = Quaternion.Euler(-BarnPitch, 0f, 0f);
        barnRoof.transform.localScale = new Vector3(8.5f, SlabThickness, 7.2f) / s;
        barnRoof.GetComponent<MeshRenderer>().sharedMaterial = snow;

        foreach (Transform t in roof.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;

        long triangles = 0;
        foreach (MeshFilter f in roof.GetComponentsInChildren<MeshFilter>()) triangles += FinaleBuilder.Triangles(f.sharedMesh);

        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        Debug.Log("[Zemheri] Gabled roof + barn roof built: " + triangles + " triangles.");
    }

    // The meshes are drawn in world metres; inside the scaled HouseRoot the piece is shrunk back by the same amount.
    private static void Piece(Transform roof, string name, Mesh mesh, Material material, float scale)
    {
        GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(roof, false);
        go.transform.localScale = Vector3.one / scale;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    // Height of the house roof's underside over a north-south position.
    private static float RoofLine(float z) => Eave + Rise * (1f - Mathf.Abs(z - ZMid) / HalfSpan);

    // Height of the barn roof's underside.
    private static float BarnLine(float z)
    {
        float pitch = BarnPitch * Mathf.Deg2Rad;
        return BarnRoofY + Mathf.Tan(pitch) * (z - BarnRoofZ) - SlabThickness * 0.5f / Mathf.Cos(pitch);
    }

    // What is seen from below: the closed eaves, the roof boarding past the gables, friezes and barge boards.
    private static Mesh BuildUnderside()
    {
        var mesh = new RoofMesh();

        // Flat soffits under the two long eaves.
        Sheet(mesh, X0, X1, Z0, Eave, SouthFace, Eave, Vector3.down);
        Sheet(mesh, X0, X1, NorthFace, Eave, Z1, Eave, Vector3.down);

        // The roof seen from underneath where it hangs past the gables, just under the snow slabs.
        const float under = 0.015f;
        foreach (Vector2 verge in new[] { new Vector2(X0, WestFace), new Vector2(EastFace, X1) })
        {
            Sheet(mesh, verge.x, verge.y, Z0, Eave - under, ZMid, Eave + Rise - under, Vector3.down);
            Sheet(mesh, verge.x, verge.y, ZMid, Eave + Rise - under, Z1, Eave - under, Vector3.down);
        }

        // Friezes between wall top and eave along the long sides and the low end of the barn.
        mesh.Span(0, WestFace - 0.03f, BarnWest, BoardFoot, Eave + 0.015f, SouthFace - 0.03f, SouthFace);
        mesh.Span(0, WestFace - 0.03f, EastFace + 0.03f, BoardFoot, Eave + 0.015f, NorthFace, NorthFace + 0.03f);
        mesh.Span(0, BarnWest - 0.03f, EastFace + 0.03f, BoardFoot, BarnLine(BarnSouth) + 0.03f, BarnSouth - 0.03f, BarnSouth);

        // Barge boards along the four sloped edges.
        float slope = Mathf.Sqrt(HalfSpan * HalfSpan + Rise * Rise);
        float angle = Mathf.Atan2(Rise, HalfSpan) * Mathf.Rad2Deg;
        foreach (float x in new[] { X0 - 0.085f, X1 + 0.085f })
            for (int side = -1; side <= 1; side += 2)
                mesh.Box(0, new Vector3(x, Eave + Rise * 0.5f - 0.05f, ZMid + side * HalfSpan * 0.5f), new Vector3(0.05f, 0.14f, slope),
                    Quaternion.Euler(side < 0 ? -angle : angle, 0f, 0f), Vector2.zero);

        return Saved(mesh, "RoofWedge");
    }

    // A rectangle of boarding from (z0, y0) to (z1, y1), across x0..x1.
    private static void Sheet(RoofMesh mesh, float x0, float x1, float z0, float y0, float z1, float y1, Vector3 outward)
    {
        float tile = HouseBlockoutBuilder.TileFor("Blockout_Ceiling");
        mesh.Quad(0, new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), outward,
            new Vector2(x0, z0) / tile, new Vector2(x1, z0) / tile, new Vector2(x1, z1) / tile, new Vector2(x0, z1) / tile);
    }

    // Upright weathered boards: both gables of the house and the two open sides under the barn's shed roof.
    private static Mesh BuildGables()
    {
        var mesh = new RoofMesh();
        var random = new System.Random(37);
        BoardRun(mesh, random, WestFace, -1f, SouthFace, NorthFace, ZMid, z => RoofLine(z) + 0.02f);
        BoardRun(mesh, random, EastFace, 1f, SouthFace, NorthFace, ZMid, z => RoofLine(z) + 0.02f);
        BoardRun(mesh, random, BarnWest, -1f, BarnSouth, SouthFace, SouthFace, z => BarnLine(z) + 0.04f);
        BoardRun(mesh, random, EastFace, 1f, BarnSouth, SouthFace, SouthFace, z => BarnLine(z) + 0.04f);
        return Saved(mesh, "GableBoards");
    }

    // Boards side by side from "from" to "to" (along z) in the plane x = face, looking along "outward" x.
    // One board edge always lies on "ridge", so the sloped tops follow the roof exactly.
    private static void BoardRun(RoofMesh mesh, System.Random random, float face, float outward, float from, float to,
        float ridge, System.Func<float, float> top)
    {
        float tile = HouseBlockoutBuilder.TileFor("Barn_Boards");   // metres of one picture, as on the barn walls
        Vector3 front = new Vector3(outward, 0f, 0f);
        for (float a = from; a < to - 0.001f;)
        {
            float b = Mathf.Min(a + FinaleBuilder.Range(random, 0.19f, 0.27f), to);
            if (to - b < 0.08f) b = to;
            if (a < ridge && b > ridge - 0.08f) b = ridge;

            float x = face + outward * FinaleBuilder.Range(random, 0f, 0.018f), back = face - outward * 0.03f;
            float ta = top(a), tb = top(b);
            float shift = FinaleBuilder.Range(random, 0f, 2f);
            Vector2 UV(float along, float y) => new Vector2(along + shift, y) / tile;

            mesh.Quad(0, new Vector3(x, BoardFoot, a), new Vector3(x, BoardFoot, b), new Vector3(x, tb, b), new Vector3(x, ta, a), front,
                UV(a, BoardFoot), UV(b, BoardFoot), UV(b, tb), UV(a, ta));
            mesh.Quad(0, new Vector3(back, BoardFoot, a), new Vector3(x, BoardFoot, a), new Vector3(x, ta, a), new Vector3(back, ta, a), Vector3.back,
                UV(0f, BoardFoot), UV(0.05f, BoardFoot), UV(0.05f, ta), UV(0f, ta));
            mesh.Quad(0, new Vector3(back, BoardFoot, b), new Vector3(x, BoardFoot, b), new Vector3(x, tb, b), new Vector3(back, tb, b), Vector3.forward,
                UV(0f, BoardFoot), UV(0.05f, BoardFoot), UV(0.05f, tb), UV(0f, tb));
            mesh.Quad(0, new Vector3(back, BoardFoot, a), new Vector3(back, BoardFoot, b), new Vector3(x, BoardFoot, b), new Vector3(x, BoardFoot, a), Vector3.down,
                UV(a, 0f), UV(b, 0f), UV(b, 0.05f), UV(a, 0.05f));
            a = b;
        }
    }

    private static Mesh Saved(RoofMesh builder, string name)
    {
        Mesh m = builder.Save(name);
        Unwrapping.GenerateSecondaryUVSet(m);
        EditorUtility.SetDirty(m);
        return m;
    }
}

using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds the explorable, claustrophobic dark wooden Attic (Çatı Arası) tucked safely inside
/// the pitched roof space above the house ceiling, accessible via a wooden ladder in the Corridor!
/// Houses the 5th & 6th broken rusted iron wool combs (completing the 7-comb 1984 lore) and an
/// inspectable Attic note explaining the iron scraping heard overhead.
/// </summary>
public static class AtticBuilder
{
    private static void P(Object o, string prop, object v) => HouseBlockoutBuilder.SetProp(o, prop, v);

    [MenuItem("Zemheri/Build/Attic (Çatı Arası)")]
    public static void BuildStandalone()
    {
        HouseScaler.Unflatten();
        BuildUnscaled();
        HouseScaler.Flatten(false);
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
    }

    public static void BuildUnscaled()
    {
        GameObject old = GameObject.Find("Attic");
        if (old != null) Object.DestroyImmediate(old);

        Material plank = HouseBlockoutBuilder.LoadMat("Blockout_Ceiling") ?? HouseBlockoutBuilder.Mat("Blockout_Ceiling", new Color(0.24f, 0.17f, 0.12f), 0.1f);
        Material wood = HouseBlockoutBuilder.LoadMat("Blockout_Door") ?? HouseBlockoutBuilder.Mat("Blockout_Door", new Color(0.20f, 0.13f, 0.08f), 0.15f);
        Material boards = Phase3Builder.Boards();
        Material iron = HouseBlockoutBuilder.LoadMat("Blockout_Comb") ?? HouseBlockoutBuilder.Mat("Blockout_Comb", new Color(0.32f, 0.30f, 0.30f), 0.55f);
        Material paper = HouseBlockoutBuilder.LoadMat("Blockout_Paper") ?? HouseBlockoutBuilder.Mat("Blockout_Paper", new Color(0.86f, 0.81f, 0.66f), 0.05f);
        Material waxM = HouseBlockoutBuilder.LoadMat("Rug_Cream") ?? paper;
        Material flameM = HouseBlockoutBuilder.LoadMat("Lamp_Glow") ?? paper;

        NoteReaderUI reader = Object.FindAnyObjectByType<NoteReaderUI>();
        AudioClip creak = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/SFX/floor_creak.mp3");
        AudioClip slam = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/SFX/door_slam.mp3");
        AudioClip drag = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/SFX/attic_comb_drag.wav");

        GameObject root = new GameObject("Attic");

        // Attic chamber tucked cleanly above House ceiling inside the main gable roof (x=2.2..8.6, z=3.9..7.1, y=2.78..4.52)
        // Scaled 1.25x -> world headroom = 2.04m, fully concealed beneath RoofBuilder's gable slopes (zero exterior clipping!)
        HouseBlockoutBuilder.Box("Attic_Floor", new Vector3(5.4f, 2.78f, 5.5f), new Vector3(6.6f, 0.12f, 3.2f), plank, root.transform).isStatic = true;
        HouseBlockoutBuilder.Box("Attic_RoofLow", new Vector3(5.4f, 4.52f, 5.5f), new Vector3(6.6f, 0.10f, 3.2f), plank, root.transform).isStatic = true;
        HouseBlockoutBuilder.Box("Attic_WallN", new Vector3(5.4f, 3.65f, 7.08f), new Vector3(6.6f, 1.75f, 0.12f), boards, root.transform).isStatic = true;
        HouseBlockoutBuilder.Box("Attic_WallS", new Vector3(5.4f, 3.65f, 3.92f), new Vector3(6.6f, 1.75f, 0.12f), boards, root.transform).isStatic = true;
        HouseBlockoutBuilder.Box("Attic_WallW", new Vector3(2.15f, 3.65f, 5.5f), new Vector3(0.12f, 1.75f, 3.2f), boards, root.transform).isStatic = true;
        HouseBlockoutBuilder.Box("Attic_WallE", new Vector3(8.65f, 3.65f, 5.5f), new Vector3(0.12f, 1.75f, 3.2f), boards, root.transform).isStatic = true;

        // Overhead timber rafters for claustrophobic village attic atmosphere
        for (int i = 0; i < 4; i++)
        {
            float rx = 3.0f + i * 1.55f;
            GameObject beam = HouseBlockoutBuilder.Box("Attic_Beam_" + i, new Vector3(rx, 4.40f, 5.5f), new Vector3(0.12f, 0.12f, 3.1f), wood, root.transform);
            Object.DestroyImmediate(beam.GetComponent<Collider>());
        }

        // IndoorVolume covering the Attic so ColdSystem knows the player is still indoors!
        GameObject volGo = new GameObject("Attic_IndoorVolume");
        volGo.transform.SetParent(root.transform, false);
        volGo.transform.position = new Vector3(5.4f, 3.65f, 5.5f);
        BoxCollider vbc = volGo.AddComponent<BoxCollider>();
        vbc.size = new Vector3(6.4f, 1.85f, 3.1f);
        vbc.isTrigger = true;
        volGo.AddComponent<IndoorVolume>();

        // Landing points (Corridor bottom vs Attic floor top)
        Transform landingUp = new GameObject("Attic_LandingUp").transform;
        landingUp.SetParent(root.transform, false);
        landingUp.position = new Vector3(7.45f, 2.90f, 5.85f);
        landingUp.eulerAngles = new Vector3(0f, -95f, 0f);

        Transform landingDown = new GameObject("Attic_LandingDown").transform;
        landingDown.SetParent(root.transform, false);
        landingDown.position = new Vector3(8.05f, 0.05f, 6.05f);
        landingDown.eulerAngles = new Vector3(0f, 180f, 0f);

        // Wooden ladder leaning against Corridor north wall (between Pantry door x=6.75 and Grandfather door x=10.25 -> at x=8.25, z=6.76!)
        GameObject ladderCorridor = new GameObject("Corridor_AtticLadder");
        ladderCorridor.transform.SetParent(root.transform, false);
        ladderCorridor.transform.position = new Vector3(8.25f, 0f, 6.76f);
        HouseBlockoutBuilder.Box("RailL", new Vector3(-0.22f, 1.30f, 0f), new Vector3(0.05f, 2.60f, 0.06f), wood, ladderCorridor.transform).GetComponent<Collider>().enabled = false;
        HouseBlockoutBuilder.Box("RailR", new Vector3(0.22f, 1.30f, 0f), new Vector3(0.05f, 2.60f, 0.06f), wood, ladderCorridor.transform).GetComponent<Collider>().enabled = false;
        for (int r = 0; r < 8; r++)
            HouseBlockoutBuilder.Box("Rung_" + r, new Vector3(0f, 0.28f + r * 0.30f, -0.02f), new Vector3(0.42f, 0.035f, 0.045f), wood, ladderCorridor.transform).GetComponent<Collider>().enabled = false;
        // Ceiling hatch square right above the ladder
        HouseBlockoutBuilder.Box("CeilingHatch", new Vector3(0f, 2.57f, -0.10f), new Vector3(0.75f, 0.05f, 0.75f), wood, ladderCorridor.transform).GetComponent<Collider>().enabled = false;
        // The dark square behind the board, shown by HatchFace while the hatch hangs open.
        GameObject hatchHole = HouseBlockoutBuilder.Box("HatchHole", new Vector3(0f, 2.555f, -0.10f), new Vector3(0.70f, 0.02f, 0.70f), HouseBlockoutBuilder.Mat("Hatch_Hole", Color.black, 0f), ladderCorridor.transform);
        hatchHole.GetComponent<Collider>().enabled = false;
        hatchHole.SetActive(false);
        BoxCollider lbc = ladderCorridor.AddComponent<BoxCollider>();
        lbc.center = new Vector3(0f, 1.3f, 0f);
        lbc.size = new Vector3(0.56f, 2.6f, 0.24f);
        LadderInteractable upLadder = ladderCorridor.AddComponent<LadderInteractable>();
        P(upLadder, "_destination", landingUp);
        P(upLadder, "_promptKey", "#ui.climb_attic");
        P(upLadder, "_isEntryToAttic", true);
        P(upLadder, "_climbClip", creak);
        P(upLadder, "_hatchSlamClip", slam);
        P(upLadder, "_atticDragClip", drag);

        // Return Hatch on the Attic floor
        GameObject returnHatch = HouseBlockoutBuilder.Box("Attic_ReturnHatch", new Vector3(7.95f, 2.875f, 6.25f), new Vector3(0.82f, 0.07f, 0.82f), wood, root.transform);
        LadderInteractable downLadder = returnHatch.AddComponent<LadderInteractable>();
        P(downLadder, "_destination", landingDown);
        P(downLadder, "_promptKey", "#ui.descend_attic");
        P(downLadder, "_isEntryToAttic", false);
        P(downLadder, "_climbClip", creak);

        // Attic Mystery Props: old timber chest + 2 broken rusted iron wool combs (#5 & #6 of the 7 forged in 1984!) + Attic Note + flickering candle
        HouseBlockoutBuilder.Box("Attic_Crate", new Vector3(3.15f, 3.10f, 5.15f), new Vector3(0.95f, 0.52f, 0.62f), wood, root.transform);
        HouseBlockoutBuilder.Box("BrokenComb_5", new Vector3(2.86f, 3.38f, 5.00f), new Vector3(0.18f, 0.025f, 0.07f), iron, root.transform).transform.localEulerAngles = new Vector3(0f, 24f, 0f);
        HouseBlockoutBuilder.Box("BrokenComb_6", new Vector3(3.26f, 3.38f, 4.98f), new Vector3(0.15f, 0.025f, 0.07f), iron, root.transform).transform.localEulerAngles = new Vector3(0f, -35f, 0f);

        NoteData atticNote = HouseBlockoutBuilder.MakeNote("Note_AtticCombs", "#note.attic_combs.title", "#note.attic_combs.body");
        GameObject noteObj = HouseBlockoutBuilder.Box("Note_AtticCombs_Obj", new Vector3(3.10f, 3.375f, 5.30f), new Vector3(0.24f, 0.015f, 0.18f), paper, root.transform);
        NoteInteractable ni = noteObj.AddComponent<NoteInteractable>();
        P(ni, "_note", atticNote);
        P(ni, "_reader", reader);
        P(ni, "_flagOnRead", "attic_combs_found");

        PlayerAndPropsBuilder.BuildCandle(root.transform, "Attic_Candle", new Vector3(3.52f, 3.37f, 4.95f), 0.78f, 4.2f, waxM, flameM);
        Debug.Log("[Zemheri] Explorable Attic (Çatı Arası) built cleanly above Corridor.");
    }
}

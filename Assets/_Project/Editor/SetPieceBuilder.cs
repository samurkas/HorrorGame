using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Puts the big scripted scenes of the night (well, covered mirror, cellar) into the house and gives them their sounds and
/// materials. They find doors, mirror and figures themselves. Safe to run repeatedly.
/// </summary>
public static class SetPieceBuilder
{
    private const string Sfx = "Assets/_Project/Audio/SFX/";
    private const string Materials = "Assets/_Project/Materials/";

    [MenuItem("Zemheri/Build/Set Pieces")]
    public static void Build()
    {
        if (Application.isPlaying) { Debug.LogWarning("[Zemheri] Leave play mode first."); return; }
        GameObject root = GameObject.Find("SetPieces");
        if (root != null) Object.DestroyImmediate(root);
        root = new GameObject("SetPieces");

        SerializedObject mirror = new SerializedObject(root.AddComponent<MirrorSetPiece>());
        Clip(mirror, "_breathShiverOld", "breath_shiver_old_2.mp3");
        Clip(mirror, "_floorCreak", "floor_creak.mp3");
        Clip(mirror, "_houseCreak", "house_creak.mp3");
        Clip(mirror, "_doorHandleRattle", "door_handle_rattle.wav");
        mirror.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject well = new SerializedObject(root.AddComponent<WellSetPiece>());
        Clip(well, "_childHum", "child_hum_1.mp3");
        Clip(well, "_childRunWood", "child_run_wood_1.mp3");
        Clip(well, "_doorSlam", "door_slam.mp3");
        Clip(well, "_doorHandleRattle", "door_handle_rattle.wav");
        Clip(well, "_doorKnockAngry", "door_knock_angry.wav");
        Clip(well, "_monsterBreathClose", "monster_breath_close.wav");
        Clip(well, "_stepSnow", "step_snow_1.mp3");
        Set(well, "_leftFootMaterial", AssetDatabase.LoadAssetAtPath<Material>(Materials + "Decal_Footprint.mat"));
        Set(well, "_rightFootMaterial", AssetDatabase.LoadAssetAtPath<Material>(Materials + "Decal_Footprint_R.mat"));
        HuntDirector hunt = Object.FindAnyObjectByType<HuntDirector>(FindObjectsInactive.Include);
        if (hunt != null) Set(well, "_walkController", new SerializedObject(hunt).FindProperty("_karakoncolosRun").objectReferenceValue);
        well.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject cellar = new SerializedObject(root.AddComponent<CellarSetPiece>());
        Clip(cellar, "_doorSlam", "door_slam.mp3");
        Clip(cellar, "_heavyThudAbove", "heavy_thud_above_1.mp3");
        Clip(cellar, "_atticCombDrag", "attic_comb_drag.wav");
        Clip(cellar, "_woodKnockInside", "wood_knock_inside_1.mp3");
        Clip(cellar, "_breathShiverOld", "breath_shiver_old_2.mp3");
        Clip(cellar, "_childHum", "child_hum_2.mp3");
        Clip(cellar, "_monsterBreathClose", "monster_breath_close.wav");
        cellar.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveScene(root.scene);
        Debug.Log("[Zemheri] Set pieces placed.");
    }

    private static void Clip(SerializedObject so, string field, string file) =>
        Set(so, field, AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + file));

    private static void Set(SerializedObject so, string field, Object value)
    {
        if (value == null) Debug.LogWarning("[Zemheri] Set pieces: nothing for " + field);
        so.FindProperty(field).objectReferenceValue = value;
    }
}

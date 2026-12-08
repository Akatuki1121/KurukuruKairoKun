using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// くるくる かいろくん のステージ見た目を整えるエディタ用スクリプト。
// 歩行範囲 (GameTuning の部屋と通路) の境界に囲いの壁を足し、練習ネジを取り除き、
// スライダーとドックと細かい部品の並びを、コード側の実座標に合わせて整える。
// 何度実行しても同じ結果になるよう、足す物は名前で探して使い回す。
// 既にある部屋の壁 (RoomWallX の実物) には触らない。
public static class KairoStageBuilder
{
    private const string StageRootName = "Stage";
    private const string RoomWallPrefabPath = "Assets/Prefabs/RoomWallX.prefab";
    private const string RoomWallMaterialPath = "Assets/Materials/Room Wall.mat";
    private const string StructureMaterialPath = "Assets/Materials/Structure.mat";

    // 壁の土台の高さ (床の上面)。既存の RoomWallX の置き方に合わせる。
    private const float WallBaseY = -0.35f;
    // 通路の壁の高さの倍率。部屋の壁 (1.5 / 1.9) のうち低い方に合わせ、
    // 部品 (部屋) より配線 (通路) が低く見えるようにする。
    private const float CorridorWallHeightScale = 1.5f;
    // 部屋の壁の並びに足す分の高さの倍率 (その並びの既存の実物に合わせる)。
    private const float Room1SouthWallHeightScale = 1.9f;
    private const float Room2EastWallHeightScale = 1.5f;

    // ドックの置き場の枠: ドックの中心から枠の中心線までの距離と、各部の大きさ。
    private const float SocketBarOffset = 0.66f;
    private const float SocketBarLength = 1.42f;
    private const float SocketBarThickness = 0.1f;
    private const float SocketBarHeight = 0.05f;
    private const float SocketBarRise = 0.045f;
    private const float SocketPostSize = 0.12f;
    private const float SocketPostHeight = 0.24f;
    private const float SocketPostRise = 0.1f;

    // 位置のずれとみなす下限 (これ以下は誤差として触らない)。
    private const float PositionTolerance = 0.01f;
    // 回転を軸に揃えたとみなす下限 (度)。
    private const float YawToleranceDegrees = 0.5f;

    private struct WallSpec
    {
        public readonly string Name;
        public readonly float CenterX;
        public readonly float CenterZ;
        public readonly float Length;
        public readonly bool AlongZ;
        public readonly float HeightScale;

        public WallSpec(string name, float centerX, float centerZ, float length, bool alongZ, float heightScale)
        {
            Name = name;
            CenterX = centerX;
            CenterZ = centerZ;
            Length = length;
            AlongZ = alongZ;
            HeightScale = heightScale;
        }
    }

    // 足す壁の一覧。中心と長さは、承認済みのレイアウト図
    // (ステージ一本道レイアウト案 v1) の壁の線分のうち、
    // シーンに実物が無い分 (通路の囲いと、門の脇の戻り) だけ。
    private static readonly WallSpec[] Walls =
    {
        // 通路A (部屋1の南の縦と、Z -4 の横)。
        new WallSpec("Enclosure wall A1", -9.6f, -1.6f, 4.8f, true, CorridorWallHeightScale),
        new WallSpec("Enclosure wall A2", -6.4f, -1.25f, 5.5f, true, CorridorWallHeightScale),
        new WallSpec("Enclosure wall A3", -6.7f, 1.5f, 0.6f, false, CorridorWallHeightScale),
        new WallSpec("Enclosure wall A4", -8.8f, -4.0f, 1.6f, false, CorridorWallHeightScale),
        new WallSpec("Enclosure wall A5", -8.0f, -4.8f, 1.6f, true, CorridorWallHeightScale),
        new WallSpec("Enclosure wall A6", -4.4f, -5.6f, 7.2f, false, CorridorWallHeightScale),
        new WallSpec("Enclosure wall A7", -4.4f, -2.4f, 7.2f, false, CorridorWallHeightScale),
        // 部屋1の南の壁の、門1の東の戻り。
        new WallSpec("Enclosure wall R1", -6.675f, 0.8f, 0.55f, false, Room1SouthWallHeightScale),
        // 部屋2の東の壁の、門2の北の戻り。
        new WallSpec("Enclosure wall R2", 7.6f, -1.975f, 0.75f, true, Room2EastWallHeightScale),
        // 通路B (門2の東の横と、X 11.4 の縦)。
        new WallSpec("Enclosure wall B1", 8.7f, -1.8f, 2.2f, false, CorridorWallHeightScale),
        new WallSpec("Enclosure wall B2", 9.5f, -5.0f, 3.8f, false, CorridorWallHeightScale),
        new WallSpec("Enclosure wall B3", 9.8f, 0.1f, 3.8f, true, CorridorWallHeightScale),
        new WallSpec("Enclosure wall B4", 13.0f, -3.25f, 0.3f, true, CorridorWallHeightScale),
        new WallSpec("Enclosure wall B5", 13.0f, -0.7f, 2.2f, true, CorridorWallHeightScale),
        new WallSpec("Enclosure wall B6", 13.0f, 1.95f, 0.1f, true, CorridorWallHeightScale),
        // 迂回路の外周。
        new WallSpec("Enclosure wall D1", 14.0f, -3.1f, 2.0f, false, CorridorWallHeightScale),
        new WallSpec("Enclosure wall D2", 15.0f, -0.6f, 5.0f, true, CorridorWallHeightScale),
        new WallSpec("Enclosure wall D3", 14.0f, 1.9f, 2.0f, false, CorridorWallHeightScale),
    };

    private static readonly string[] PracticeNames =
    {
        "Practice screw", "Practice screw reverse", "Practice pedestal"
    };

    private static readonly string[] SliderNames =
    {
        "Slider block", "Slider top", "Slider stop A", "Slider stop B"
    };

    // 細かい部品のうち、回転を軸に揃える対象 (モジュールの部品配置のように整然と置く)。
    private static readonly string[] TidyPrefabNames =
    {
        "SmallChip", "ICChip", "Resistor"
    };

    [MenuItem("Kairo/ステージ見た目を整える")]
    public static void BuildAll()
    {
        GameObject stage = GameObject.Find(StageRootName);
        if (stage == null)
        {
            Debug.LogError("ステージ見た目の整え失敗: Stage が見つかりません");
            return;
        }
        Transform root = stage.transform;
        var log = new System.Text.StringBuilder();
        RemoveDecorations(root, log);
        BuildWalls(root, log);
        RemovePractice(root, log);
        AlignSlider(root, log);
        BuildDockSockets(root, log);
        VerifyDoors(root, log);
        TidyDecorations(root, log);
        AlignModuleParts(root, log);
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("ステージ見た目の整えが終わりました:\n" + log);
    }

    private static Transform FindChild(Transform parent, string name)
    {
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == name) return child;
        }
        return null;
    }

    // 通路と門の脇に、囲いの壁 (RoomWallX) を足す。既にある部屋の壁には触らない。
    private static void BuildWalls(Transform root, System.Text.StringBuilder log)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoomWallPrefabPath);
        if (prefab == null)
        {
            log.AppendLine("壁: RoomWallX プレハブが見つからず、壁は足せませんでした");
            return;
        }
        int created = 0;
        int updated = 0;
        foreach (WallSpec spec in Walls)
        {
            Transform existing = root.Find(spec.Name);
            GameObject wall;
            if (existing == null)
            {
                wall = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
                wall.name = spec.Name;
                created++;
            }
            else
            {
                wall = existing.gameObject;
                updated++;
            }
            wall.transform.localPosition = new Vector3(spec.CenterX, WallBaseY, spec.CenterZ);
            wall.transform.localRotation = Quaternion.Euler(0f, spec.AlongZ ? 90f : 0f, 0f);
            wall.transform.localScale = new Vector3(spec.Length, spec.HeightScale, 1f);
        }
        log.AppendLine($"壁: {created} 本を足し、{updated} 本は置き直しました (全部で {Walls.Length} 本)");
    }

    // 練習ネジを取り除く。コード側の参照は無い (探す名前の一覧に含まれない) ことを確認済み。
    private static void RemovePractice(Transform root, System.Text.StringBuilder log)
    {
        foreach (string name in PracticeNames)
        {
            Transform target = FindChild(root, name);
            if (target == null)
            {
                log.AppendLine($"練習ネジ: {name} は既にありません");
                continue;
            }
            Object.DestroyImmediate(target.gameObject);
            log.AppendLine($"練習ネジ: {name} を取り除きました");
        }
    }

    // 装飾を落とす。確定したデザインは「一本道のネジ部屋と通路にドック3か所」で、
    // 細かいパーツが乱雑に散らばるのは意図に反する (本人の言葉)。装飾はコードから
    // 参照されていないので、外しても遊びの流れは変わらない。壁とドックの枠より先に
    // 落とすこと。先に Builder の残りを実行すると、壁と装飾が重なって余計に散って見える。
    // 対象 (2026-12-08 の照らし合わせで落とすと揃えた分):
    //   練習ネジ一式、細かい部品の散布 (HeaderPin / SmallChip / ICChip のプレハブ実物)、
    //   拾えない粒と加速帯まわりの残置 (Charge particle / Gold particle / Gold strip /
    //   BoostStrip / Chevron)、天井梁と壁パネル (Ceiling beam / Wall panel / Wall trim)、
    //   天蓋 (Canopy)、扉の dome と trim、ゴールの旗と輪とビーコン、
    //   トランスとコイルと木箱の単品の小物。
    // 残す分: 回路線、ドック、ネジ、扉、モジュールの隅の部品、囲い壁。
    private static readonly string[] DecorNamePrefixes =
    {
        "Practice", "Charge particle", "Gold particle", "Gold strip", "BoostStrip",
        "Chevron", "Ceiling beam", "Wall panel", "Wall trim", "Canopy",
        "Goal flag", "Goal ring", "Goal beacon", "Transformer", "Coil", "Crate",
        "Door dome", "Door trim"
    };
    private static readonly string[] DecorPrefabNames = { "HeaderPin", "SmallChip", "ICChip" };

    private static void RemoveDecorations(Transform root, System.Text.StringBuilder log)
    {
        var targets = new System.Collections.Generic.List<Transform>();
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child == root) continue;
            bool match = false;
            foreach (string prefix in DecorNamePrefixes)
            {
                if (child.name.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase)) { match = true; break; }
            }
            if (!match)
            {
                GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject);
                if (source != null)
                {
                    foreach (string prefabName in DecorPrefabNames)
                    {
                        if (source.name.StartsWith(prefabName, System.StringComparison.OrdinalIgnoreCase)) { match = true; break; }
                    }
                }
            }
            if (!match) continue;
            // 親も対象になっている場合は、親ごと消えるので子は数えない。
            bool parentMatched = false;
            for (Transform p = child.parent; p != null && p != root; p = p.parent)
            {
                if (targets.Contains(p)) { parentMatched = true; break; }
            }
            if (!parentMatched) targets.Add(child);
        }
        foreach (Transform target in targets)
        {
            string name = target.name;
            Object.DestroyImmediate(target.gameObject);
            log.AppendLine($"装飾: {name} を取り除きました");
        }
        log.AppendLine($"装飾: {targets.Count} 個を取り除きました");
    }

    // スライダーの実物を、コード側の往復の中心 (SliderCenter) の線に揃える。
    // 実行時の位置は毎フレーム、コードが SliderCenter から書き直すので、
    // シーン側はそれに合わせておく。
    private static void AlignSlider(Transform root, System.Text.StringBuilder log)
    {
        foreach (string name in SliderNames)
        {
            Transform target = FindChild(root, name);
            if (target == null)
            {
                log.AppendLine($"スライダー: {name} が見つかりません");
                continue;
            }
            Vector3 position = target.position;
            if (Mathf.Abs(position.z - GameTuning.SliderCenterZ) <= PositionTolerance)
            {
                log.AppendLine($"スライダー: {name} は既に Z {GameTuning.SliderCenterZ} の線にあります");
                continue;
            }
            float before = position.z;
            position.z = GameTuning.SliderCenterZ;
            target.position = position;
            log.AppendLine($"スライダー: {name} の Z を {before} から {GameTuning.SliderCenterZ} へ揃えました");
        }
    }

    // 各ドックに、かいろくんの置き場と読み取れる枠 (ソケット) を付ける。
    // ドックの座標は動かさない。枠はドックの板より外側に置き、
    // 現在地マーカー (ドックの上に置かれる板) と重ならない寸法にする。
    private static void BuildDockSockets(Transform root, System.Text.StringBuilder log)
    {
        Material barMaterial = AssetDatabase.LoadAssetAtPath<Material>(RoomWallMaterialPath);
        Material postMaterial = AssetDatabase.LoadAssetAtPath<Material>(StructureMaterialPath);
        for (int i = 1; i <= GameTuning.SpinNodeCount; i++)
        {
            Transform dock = FindChild(root, "Ball dock " + i);
            if (dock == null)
            {
                log.AppendLine($"置き場: Ball dock {i} が見つかりません");
                continue;
            }
            string groupName = "Dock socket " + i;
            Transform existing = root.Find(groupName);
            if (existing != null) Object.DestroyImmediate(existing.gameObject);
            var group = new GameObject(groupName);
            group.transform.SetParent(root, false);
            group.transform.position = dock.position;
            Transform parent = group.transform;
            AddSocketPiece(parent, "Socket bar N",
                new Vector3(0f, SocketBarRise, SocketBarOffset),
                new Vector3(SocketBarLength, SocketBarHeight, SocketBarThickness), barMaterial);
            AddSocketPiece(parent, "Socket bar S",
                new Vector3(0f, SocketBarRise, -SocketBarOffset),
                new Vector3(SocketBarLength, SocketBarHeight, SocketBarThickness), barMaterial);
            AddSocketPiece(parent, "Socket bar E",
                new Vector3(SocketBarOffset, SocketBarRise, 0f),
                new Vector3(SocketBarThickness, SocketBarHeight, SocketBarLength), barMaterial);
            AddSocketPiece(parent, "Socket bar W",
                new Vector3(-SocketBarOffset, SocketBarRise, 0f),
                new Vector3(SocketBarThickness, SocketBarHeight, SocketBarLength), barMaterial);
            AddSocketPiece(parent, "Socket post NE",
                new Vector3(SocketBarOffset, SocketPostRise, SocketBarOffset),
                new Vector3(SocketPostSize, SocketPostHeight, SocketPostSize), postMaterial);
            AddSocketPiece(parent, "Socket post NW",
                new Vector3(-SocketBarOffset, SocketPostRise, SocketBarOffset),
                new Vector3(SocketPostSize, SocketPostHeight, SocketPostSize), postMaterial);
            AddSocketPiece(parent, "Socket post SE",
                new Vector3(SocketBarOffset, SocketPostRise, -SocketBarOffset),
                new Vector3(SocketPostSize, SocketPostHeight, SocketPostSize), postMaterial);
            AddSocketPiece(parent, "Socket post SW",
                new Vector3(-SocketBarOffset, SocketPostRise, -SocketBarOffset),
                new Vector3(SocketPostSize, SocketPostHeight, SocketPostSize), postMaterial);
            log.AppendLine($"置き場: Ball dock {i} に枠を付けました");
        }
    }

    private static void AddSocketPiece(Transform parent, string name, Vector3 localPosition, Vector3 localScale, Material material)
    {
        var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
        piece.name = name;
        piece.transform.SetParent(parent, false);
        piece.transform.localPosition = localPosition;
        piece.transform.localScale = localScale;
        var collider = piece.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);
        if (material != null) piece.GetComponent<Renderer>().sharedMaterial = material;
    }

    // 門の実物が、コード側の門の中心 (DoorCenter) にあるか確かめる。
    // ずれていたら、中心に合わせて置き直す (門の当たり判定はコード側の座標で決まるため)。
    private static void VerifyDoors(Transform root, System.Text.StringBuilder log)
    {
        for (int i = 0; i < GameTuning.SpinNodeCount; i++)
        {
            Transform door = FindChild(root, "Door " + (i + 1));
            if (door == null)
            {
                log.AppendLine($"門: Door {i + 1} が見つかりません");
                continue;
            }
            Vector3 position = door.position;
            float expectedX = GameTuning.DoorCenterX[i];
            float expectedZ = GameTuning.DoorCenterZ[i];
            if (Mathf.Abs(position.x - expectedX) <= PositionTolerance &&
                Mathf.Abs(position.z - expectedZ) <= PositionTolerance)
            {
                log.AppendLine($"門: Door {i + 1} は中心 ({expectedX}, {expectedZ}) にあります");
                continue;
            }
            position.x = expectedX;
            position.z = expectedZ;
            door.position = position;
            log.AppendLine($"門: Door {i + 1} を中心 ({expectedX}, {expectedZ}) へ置き直しました");
        }
    }

    // 細かい部品 (チップと抵抗) の回転を、90 度単位の軸に揃える。
    // モジュール基板の部品配置のように、向きが揃って見えるようにするため。
    // 位置は元のまとまりのまま動かさない。
    private static void TidyDecorations(Transform root, System.Text.StringBuilder log)
    {
        int seen = 0;
        int snapped = 0;
        foreach (Transform child in root)
        {
            GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject);
            if (source == null) continue;
            if (System.Array.IndexOf(TidyPrefabNames, source.name) < 0) continue;
            seen++;
            float yaw = child.eulerAngles.y;
            float snappedYaw = Mathf.Round(yaw / 90f) * 90f;
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, snappedYaw)) <= YawToleranceDegrees) continue;
            child.rotation = Quaternion.Euler(0f, snappedYaw, 0f);
            snapped++;
        }
        log.AppendLine($"細かい部品: {seen} 個のうち {snapped} 個の回転を 90 度単位に揃えました");
    }

    // 基板の隅の部品を、取り付け穴 (Mount hole) の中心に合わせる。
    private static void AlignModuleParts(Transform root, System.Text.StringBuilder log)
    {
        AlignToMountHole(root, log, "Module button", -17.2f, -9.7f);
        AlignToMountHole(root, log, "Module button top", -17.2f, -9.7f);
        AlignToMountHole(root, log, "Module LED", -17.2f, 9.7f);
    }

    private static void AlignToMountHole(Transform root, System.Text.StringBuilder log, string name, float x, float z)
    {
        Transform target = FindChild(root, name);
        if (target == null)
        {
            log.AppendLine($"隅の部品: {name} が見つかりません");
            return;
        }
        Vector3 position = target.position;
        if (Mathf.Abs(position.x - x) <= PositionTolerance && Mathf.Abs(position.z - z) <= PositionTolerance)
        {
            log.AppendLine($"隅の部品: {name} は既に取り付け穴の中心にあります");
            return;
        }
        position.x = x;
        position.z = z;
        target.position = position;
        log.AppendLine($"隅の部品: {name} を取り付け穴の中心 ({x}, {z}) へ揃えました");
    }
}

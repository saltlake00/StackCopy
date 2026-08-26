using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// StackCopy(링스택) WebGL → itch.io 배포 전용 빌드 세팅.
///
/// 문제: 이전에는 매 빌드마다 WebGL.wasm.unityweb 등 파일명이 그대로라,
/// itch.io CDN이 이전 캐시를 유지해 새 빌드가 반영되지 않았음.
///
/// 해결: nameFilesAsHashes = true 로 설정하면 각 빌드의 파일명이 내용 해시로
/// 바뀌어 캐시 문제가 근본적으로 사라진다. 셰이더 스트리핑과 한글 폰트도 보장.
///
/// 사용법:
///   1) Tools > StackCopy > [1] WebGL 빌드 프로필 생성 (설정 적용)
///      → Build Profiles 창에 "WebGL itch.io" 프로필이 생긴다. 그걸 선택하고
///         Build 버튼을 눌러 직접 빌드.
///   2) Tools > StackCopy > [2] WebGL 빌드 + zip (원클릭 자동) — 설정부터
///      빌드·zip까지 한 번에 처리.
/// </summary>
public static class StackCopyWebGLBuild
{
    const string MenuRoot = "Tools/StackCopy";

    // ---------- [1] Build Profile 생성 (설정 적용, 사용자가 직접 Build) ----------

    [MenuItem(MenuRoot + "/[1] WebGL itch.io 빌드 프로필 생성")]
    public static void CreateWebGLProfile()
    {
        // WebGL로 플랫폼 전환 (활성 플랫폼 GUID를 얻기 위함)
        EditorUserBuildSettings.SwitchActiveBuildTarget(
            BuildTargetGroup.WebGL, BuildTarget.WebGL);

        ApplyItchFriendlySettings();
        AssetDatabase.SaveAssets();

        // WebGL Build Profile 생성 (Unity 6 API).
        // 프로필 생성이 실패해도 설정(nameFilesAsHashes 등)은 이미 적용됨.
        try
        {
            var guid = EditorUserBuildSettings.activePlatformGuid;
            var profile = BuildProfile.CreateBuildProfile(guid, "WebGL itch.io");
            AssetDatabase.SaveAssets();
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[StackCopy] Build Profile 생성 실패 (설정은 적용됨): " + e.Message);
        }

        EditorUtility.DisplayDialog("완료",
            "WebGL itch.io 빌드 프로필이 생성되었습니다.\n\n" +
            "Build Profiles 창(File > Build Profiles)에서\n" +
            "'WebGL itch.io' 프로필을 선택하고 Build 버튼을 누르세요.\n\n" +
            "(이미 셰이더/폰트 설정이 적용되어 있습니다)",
            "OK");
    }

    // ---------- [2] 원클릭 빌드 + zip ----------

    [MenuItem(MenuRoot + "/[2] WebGL 빌드 + zip (원클릭)")]
    public static void BuildWebGLWithZip()
    {
        EditorUserBuildSettings.SwitchActiveBuildTarget(
            BuildTargetGroup.WebGL, BuildTarget.WebGL);

        ApplyItchFriendlySettings();
        AssetDatabase.SaveAssets();

        string projectDir = Directory.GetCurrentDirectory();
        string outDir = Path.Combine(projectDir, "Builds", "WebGL_itch");

        // 기존 출력 폴더 클리어 (잔재 제거)
        if (Directory.Exists(outDir))
        {
            // 잠긴 파일 있을 수 있으니 시도
            try { Directory.Delete(outDir, true); }
            catch { /* 무시 */ }
        }

        string[] scenes = EditorBuildSettings.scenes
            .Where(s => s.enabled)
            .Select(s => s.path)
            .ToArray();

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outDir,
            target = BuildTarget.WebGL,
            options = BuildOptions.None,
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);

        if (report.summary.result != BuildResult.Succeeded)
        {
            EditorUtility.DisplayDialog("빌드 실패",
                "WebGL 빌드에 실패했습니다. 콘솔 로그를 확인하세요.\n" +
                report.summary.ToString(), "OK");
            return;
        }

        // zip 생성
        string zipPath = Path.Combine(projectDir, "Builds", "RingStack-WebGL-itch.zip");
        CreateZip(outDir, zipPath);

        EditorUtility.DisplayDialog("완료",
            "WebGL 빌드 + zip 생성 완료!\n\n" + zipPath +
            "\n\n이 zip을 itch.io에 업로드하세요.",
            "OK");
        // 프로젝트 뷰 새로고침
        AssetDatabase.Refresh();
    }

    // ---------- 공통: itch.io 친화 WebGL 설정 ----------

    static void ApplyItchFriendlySettings()
    {
        // ★ 핵심: 파일명을 내용 해시로 → itch.io 캐시 문제 근본 해결
        PlayerSettings.WebGL.nameFilesAsHashes = true;

        // 브라우저 캐시 우회 강화 (index.html도 must-revalidate)
        PlayerSettings.WebGL.dataCaching = true;

        // 압축: Disabled 유지 (현재 프로젝트 상태).
        // 압축(Brotli/Gzip)은 파일을 더 줄여주지만 itch.io의
        // Content-Encoding 헤더 설정에 따라 로드가 어긋날 수 있어
        // 캐시 문제 해결 후 안정적으로 도는 상태를 유지한다.
        // (파일명 해시만 켜도 itch.io 캐시 문제는 해결된다.)
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;

        // 커스텀 셰이더를 Always Included에 보장 (스트리핑 방지)
        EnsureShaderAlwaysIncluded("Custom/ToonNPR");
        EnsureShaderAlwaysIncluded("Custom/TranslucentUnlit");

        Debug.Log("[StackCopy] itch.io 친화 WebGL 설정 적용됨 " +
                  "(nameFilesAsHashes=true, 셰이더 포함 보장)");
    }

    static void EnsureShaderAlwaysIncluded(string shaderName)
    {
        var graphicsSettings =
            UnityEngine.Rendering.GraphicsSettings.GetGraphicsSettings();
        var so = new SerializedObject(graphicsSettings);
        var prop = so.FindProperty("m_AlwaysIncludedShaders");
        var shader = Shader.Find(shaderName);

        if (shader == null)
        {
            Debug.LogWarning($"[StackCopy] 셰이더를 찾을 수 없음: {shaderName}");
            return;
        }

        // 이미 포함되어 있으면 스킵
        for (int i = 0; i < prop.arraySize; i++)
        {
            if (prop.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                return;
        }

        prop.arraySize++;
        prop.GetArrayElementAtIndex(prop.arraySize - 1).objectReferenceValue = shader;
        so.ApplyModifiedProperties();
        Debug.Log($"[StackCopy] 셰이더 Always Included 추가: {shaderName}");
    }

    static void CreateZip(string sourceDir, string zipPath)
    {
        if (File.Exists(zipPath)) File.Delete(zipPath);

        using (var zip = new System.IO.Compression.ZipArchive(
            File.Create(zipPath), System.IO.Compression.ZipArchiveMode.Create))
        {
            foreach (string file in Directory.GetFiles(sourceDir, "*",
                SearchOption.AllDirectories))
            {
                // 아카이브 내 경로: 상대 경로 + 슬래시 정규화
                string rel = Path.GetRelativePath(sourceDir, file)
                    .Replace('\\', '/');
                var entry = zip.CreateEntry(rel,
                    System.IO.Compression.CompressionLevel.Optimal);
                using var es = entry.Open();
                using var fs = File.OpenRead(file);
                fs.CopyTo(es);
            }
        }
        Debug.Log($"[StackCopy] zip 생성 완료: {zipPath}");
    }
}

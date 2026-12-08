using System.Collections;
using LibertyHell.GameLoop;
using LibertyHell.Interaction;
using LibertyHell.SceneIntegration;
using LibertyHell.SlotMachine;
using LibertyHell.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

public class NewRoomSceneTests
{
    [UnityTest]
    public IEnumerator NewRoomConnectsModelsSpinPauseAndShop()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/RunNewRoom.unity");
        // Inspect source meshes before static batching replaces them in Play Mode.
        Assert.IsNotNull(GameObject.Find("Room — new models"));
        Assert.IsNotNull(GameObject.Find("новый автомат3"));
        Assert.IsNotNull(GameObject.Find("магазин"));
        Assert.IsNotNull(GameObject.Find("стол"));
        Assert.Greater(CountModelInstances("Assets/TeamAssets/models/банка пива.fbx"), 0,
            "The room must contain an instance of the beer can model, regardless of its scene name.");
        Assert.Greater(CountModelInstances("Assets/TeamAssets/models/шприц.fbx"), 0,
            "The room must contain an instance of the syringe model, regardless of its scene name.");
        foreach (var renderer in GameObject.Find("Room — new models").GetComponentsInChildren<Renderer>())
            Assert.IsNotNull(renderer.sharedMaterial.mainTexture);
        var stock=GameObject.Find("Shelf stock");Assert.IsNotNull(stock);
        Assert.Greater(stock.GetComponentsInChildren<Renderer>().Length, 0,
            "The shelf stock must contain visible props; their number can change with the room layout.");
        var wallMeshes=new System.Collections.Generic.HashSet<Mesh>();
        foreach(var wall in new[]{"СТЕНА ЛЕВАЯ","СТЕНА правая","СТЕНА передняя","СТЕНА задняя"})
            wallMeshes.Add(GameObject.Find(wall).GetComponentInChildren<MeshFilter>().sharedMesh);
        Assert.AreEqual(4,wallMeshes.Count);
        yield return new EnterPlayMode();
        yield return null;
        var player=Object.FindFirstObjectByType<PlayerInteraction>();
        var slot=Object.FindFirstObjectByType<SlotSceneInteraction>();
        var shop=Object.FindFirstObjectByType<ShopSceneInteraction>();
        var view=Object.FindFirstObjectByType<SlotPresentation>();
        var sources=view.GetComponents<AudioSource>();
        Assert.AreEqual(2,sources.Length);
        var music=System.Array.Find(sources,source=>source.loop);
        Assert.IsNotNull(music);
        Assert.AreEqual("ambient",music.clip.name);
        float ambientVolume = (float)typeof(SlotPresentation).GetField("ambientVolume",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(view);
        Assert.AreEqual(ambientVolume, music.volume, .001f);
        var rollingClip=(AudioClip)typeof(SlotPresentation).GetField("rollingSound",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(view);
        Assert.IsNotNull(rollingClip);
        Assert.AreEqual(3f,rollingClip.length,.15f);
        var ui=Object.FindFirstObjectByType<GameUI>();
        var run=Object.FindFirstObjectByType<RunBootstrap>().State;
        typeof(PlayerInteraction).GetMethod("OnApplicationFocus", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(player, new object[] { true });
        Physics.SyncTransforms();player.RefreshTarget();Assert.AreSame(slot,player.CurrentTarget);
        float spinStarted = Time.time;
        Assert.IsTrue(slot.Interact());Assert.AreEqual(90,run.Money);
        var spin=Object.FindFirstObjectByType<SlotSpinBehaviour>();
        var expectedResult=spin.PendingResult.Value;Assert.AreEqual(5,expectedResult.ReelCount);
        ui.Pause();yield return new WaitForSecondsRealtime(.1f);Assert.IsTrue(view.IsSpinning);
        ui.Resume();float deadline=Time.realtimeSinceStartup+5;
        while(view.IsSpinning && Time.realtimeSinceStartup<deadline)yield return null;
        Assert.IsFalse(view.IsSpinning);Assert.IsFalse(run.IsSpinInProgress);
        Assert.GreaterOrEqual(Time.time - spinStarted, 1.95f);
        Assert.Less(Time.time - spinStarted, 2.5f);
        player.transform.LookAt(shop.transform.position);Physics.SyncTransforms();player.RefreshTarget();
        Assert.AreSame(shop,player.CurrentTarget);Assert.IsTrue(shop.Interact());Assert.IsTrue(ui.IsShopOpen);
        ui.CloseShop();
        ui.ShowSpinResult(new AppliedSpinResult(new SlotResult(new[]{SlotSymbol.A,SlotSymbol.B,SlotSymbol.X,SlotSymbol.Y,SlotSymbol.H},0,20),20));
        var message=(string)typeof(GameUI).GetField("spinMessage",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(ui);
        StringAssert.Contains("Вишня | Лимон | Колокольчик | Алмаз | Череп",message);
        // Every outcome must stop on its own printed icon on the new tape.
        var root=GameObject.Find("Slot Machine Model").transform.Find("drums");
        var initial=root.Find("Reel 1").localRotation;
        view.ResetDisplay();initial=root.Find("Reel 1").localRotation;
        float[] angles={0,315.2f,270.4f,91.2f,180.8f};
        typeof(SlotPresentation).GetField("spinDuration",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(view,.1f);
        for(int i=0;i<5;i++){
            Assert.IsTrue(view.StartSpin(new SlotResult(new[]{(SlotSymbol)i,(SlotSymbol)i,(SlotSymbol)i,(SlotSymbol)i,(SlotSymbol)i},0,0)));
            deadline=Time.realtimeSinceStartup+3;
            while(view.IsSpinning && Time.realtimeSinceStartup<deadline)yield return null;
            Assert.IsFalse(view.IsSpinning);
            for(int reel=1;reel<=5;reel++)
            {
                var expected=initial*Quaternion.AngleAxis(angles[i],Vector3.forward);
                Assert.Less(Quaternion.Angle(expected.normalized,root.Find("Reel "+reel).localRotation.normalized),.1f);
            }
        }
        yield return new ExitPlayMode();
    }

    private static int CountModelInstances(string assetPath)
    {
        Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>(assetPath), "Missing model asset: " + assetPath);
        int count = 0;
        foreach (var filter in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            if (filter.sharedMesh != null && AssetDatabase.GetAssetPath(filter.sharedMesh) == assetPath)
                count++;
        return count;
    }
}

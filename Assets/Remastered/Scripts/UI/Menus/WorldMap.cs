using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class WorldMap : KobotoMono {

    public UIDrag dragControl;
    public DragCam dragCam;
    public SwipeCam swipeCam;

    CameraController camController;
    LevelSelector[] levelSelectors;
    RectTransform buttons;
    AudioSource music;
    bool leaving;

    const float musicFadeTime = 0.5f;

    void Start() {
        // The same as on the world select screen.
        music = Instantiate(Resources.Load<AudioSource>("Music/kubrik_map"), transform);
        music.Play();

        ListenToPointerEvents();
       // dragControl.dragDelegate = this;
        camController = GetComponent<CameraController>();
        levelSelectors = GetComponentsInChildren<LevelSelector>();

        int currentWorldNumber = ProgressManager.CurrentWorldNumber;

        // The map belongs to the world its scene is named after.
        var match = System.Text.RegularExpressions.Regex.Match(gameObject.scene.name, @"^World(\d+)_Map$");
        if (match.Success) {
            ProgressManager.ApplyWorldBackground(int.Parse(match.Groups[1].Value), gameObject.scene);
        }

      
        for (int i=0; i<levelSelectors.Length; i++) {
            int levelNumber = i + 1;
            bool isUnlocked = ProgressManager.instance.IsLevelUnlocked (currentWorldNumber, levelNumber);
            bool isSelected = levelNumber == ProgressManager.CurrentLevelNumber;
            levelSelectors[i].Setup(this, levelNumber, isUnlocked, isSelected);
            if (isUnlocked) {
                levelSelectors[i].ShowTokens(ProgressManager.instance.GetLevelProgress(currentWorldNumber, levelNumber));
                swipeCam.AddTarget (levelSelectors [i].transform.position);
            }
            levelSelectors [i].Highlight (isSelected);
        
                
        }

        if (levelSelectors.Length > 0) {
            CloudDrift.StartClouds(gameObject.scene, levelSelectors[0].transform.position.z,
                levelSelectors[levelSelectors.Length - 1].transform.position.z, 1f);
        }

        // Start the drag camera on the current level's house, framed the way the scene frames the
        // first one (the World 2 path is about 270 m long, too far to drag back each time).
        int selected = ProgressManager.CurrentLevelNumber - 1;
        if (selected > 0 && selected < levelSelectors.Length) {
            Vector3 shift = levelSelectors[selected].transform.position - levelSelectors[0].transform.position;
            shift.x = 0f;
            dragCam.transform.position += shift;
        }

        camController.RegisterCamera("Drag", dragCam);
        camController.RegisterCamera("Swipe", swipeCam);
 
        camController.SwitchToCamera ("Drag");

        // Back to the world select screen (the original map's back button), beside the settings button.
        buttons = MenuParts.AddCanvas("MapButtons", 900);
        SceneManager.MoveGameObjectToScene(buttons.gameObject, gameObject.scene);
        const float height = 95f;
        Button back = MenuParts.AddBox(buttons, "Worlds", BackToWorldSelect);
        MenuParts.Place((RectTransform)back.transform, new Vector2(0f, 1f),
            new Vector2(MenuParts.IconInset.x + MenuParts.IconSize + 36f, -MenuParts.IconInset.y - (MenuParts.IconSize - height) * 0.5f),
            new Vector2(270f, height));
    }

    public void Update() {
        buttons.gameObject.SetActive(!LevelListMenu.IsOpenOrJustClosed);
        if (Input.GetKeyDown(KeyCode.Escape) && !LevelListMenu.IsOpenOrJustClosed && !SettingsScreen.IsOpen) {
            BackToWorldSelect();
        }
    }

    void BackToWorldSelect() {
        if (AppController.Instance != null) {
            Leave(AppController.Instance.LoadWorldSelect);
        }
    }

    // Once the music has faded.
    void Leave(System.Action go) {
        if (!leaving) StartCoroutine(FadeAndLeave(go));
    }

    IEnumerator FadeAndLeave(System.Action go) {
        leaving = true;
        yield return MusicPlayer.FadeOut(music, musicFadeTime);
        go();
    }


    public void SelectLevel(LevelSelector selector) {
        if (leaving) return;
        Sfx.Click();
        
        for (int i=0; i<levelSelectors.Length; i++) {
            if (selector == levelSelectors[i]) {
                levelSelectors[i].Show(true);
                swipeCam.JumpToTarget(i);
                camController.LerpToCamera("Swipe", 0.25f);
            } else {
                levelSelectors[i].Show(false);
            }
        }
    }

    public void PlayLevel(int levelNumber) {
        if (leaving) return;
        Sfx.Play(ESound.StartLevel);
        Leave(() => AppController.Instance.PlayLevel(ProgressManager.CurrentWorldNumber, levelNumber));
    }

    protected override void OnPointerDown (UnityEngine.EventSystems.PointerEventData eventData)
    {
        if (camController.IsCamActive("Swipe")) {
            camController.LerpToCamera("Drag", 0.6f);
            for (int i=0; i<levelSelectors.Length; i++) {
                levelSelectors[i].Show(false);
            }
        }
    }

   
            

}

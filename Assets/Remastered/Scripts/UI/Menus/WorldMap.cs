using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class WorldMap : KobotoMono {

    public UIDrag dragControl;
    public DragCam dragCam;
    public SwipeCam swipeCam;

    CameraController camController;
    LevelSelector[] levelSelectors;


    void Start() {
        ListenToPointerEvents();
       // dragControl.dragDelegate = this;
        camController = GetComponent<CameraController>();
        levelSelectors = GetComponentsInChildren<LevelSelector>();

        int currentWorldNumber = ProgressManager.CurrentWorldNumber;

      
        for (int i=0; i<levelSelectors.Length; i++) {
            int levelNumber = i + 1;
            bool isUnlocked = ProgressManager.instance.IsLevelUnlocked (currentWorldNumber, levelNumber);
            bool isSelected = levelNumber == ProgressManager.CurrentLevelNumber;
            levelSelectors[i].Setup(this, levelNumber, isUnlocked, isSelected);
            if (isUnlocked) {
                swipeCam.AddTarget (levelSelectors [i].transform.position);
            }
            levelSelectors [i].Highlight (isSelected);
        
                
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

    }

    public void Update() {
        if (Input.GetKeyDown(KeyCode.Escape) && !LevelListMenu.IsOpenOrJustClosed && !DebugScreen.IsOpen) {
            BackToWorldSelect();
        }
    }

    // Back to the world select screen (the original map's back button), top left.
    void OnGUI() {
        if (LevelListMenu.IsOpenOrJustClosed || DebugScreen.IsOpen) {
            return;
        }
        GUIScale.Apply();
        if (GUI.Button(new Rect(10, 10, 120, 36), "< Worlds")) {
            BackToWorldSelect();
        }
    }

    void BackToWorldSelect() {
        if (AppController.Instance != null) {
            AppController.Instance.LoadWorldSelect();
        }
    }


    public void SelectLevel(LevelSelector selector) {
        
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
        AppController.Instance.PlayLevel(ProgressManager.CurrentWorldNumber, levelNumber);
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

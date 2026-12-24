using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using System.Linq;

[System.Serializable]
public class KobotoSpawnInfo{
    public EKobotoType kobotoType;
    public Transform spawnPoint;
}


[System.Serializable]
public class ToolLimit {
    public EAttachmentType tool;
    [Tooltip("How many creatures can carry this tool at once.")]
    public int count = 1;
}

public class Level : KobotoMono {

    public KobotoSpawnInfo[] kobotoSpawnInfo;
    public List<EAttachmentType> availableAttachments;

    [Tooltip("Jetpack burns each creature starts with (original levels used 0, 1, 2, 4, 25 or 99). Pickups add more.")]
    public int startingJetpacks = 0;
    [Tooltip("Optional: tools that only a limited number of creatures can carry at once. Tools not listed are unlimited.")]
    public List<ToolLimit> toolLimits = new List<ToolLimit>();


    public CameraController cameraController;
    public GameCam gameCam;
    public DragCam mapCam;
    public IntroCam introCam;
    public KCam winCam;

    public MusicTrack musicTrack = MusicTrack.World1;

    [HideInInspector]
    public List<Koboto> kobotos;
    [HideInInspector]
    public List<LevelObjectBase> levelObjects;
    public List<LevelZone> levelZones;

    Koboto selectedKoboto;

    Transform kobotoParent;

    Bounds levelBounds;

    IEnumerator Start() {
        if (GameManager.Instance == null) {
            Instantiate(Resources.Load<GameObject>("Game"));
        }
        while (GameManager.Instance == null) {
            yield return null;
        }
        if (introCam == null) {
            introCam = FindTaggedInScene<IntroCam>("K_INTRO_CAM");
        }
        if (gameCam == null) {
            gameCam = FindTaggedInScene<GameCam>("K_GAMECAM");
        }
        if (winCam == null) {
            winCam = FindTaggedInScene<KCam>("K_WIN_CAM");
        }
        if (mapCam ==null) {
            mapCam = FindTaggedInScene<DragCam>("K_MAP_CAM");
        }
        GameManager.Instance.currentLevel = this;
        cameraController.RegisterCamera("Game", gameCam);
        cameraController.RegisterCamera("Map", mapCam);
        cameraController.RegisterCamera ("Intro", introCam);
        cameraController.RegisterCamera ("Win", winCam);
        // The level is on screen for some frames before the intro begins, longer on a phone: show the
        // intro's first view from the start.
        ShowIntroStart();
    }

    void ShowIntroStart() {
        if (introCam == null) {
            cameraController.SwitchToCamera("Game");
            return;
        }
        introCam.MoveToStart();
        cameraController.SwitchToCamera("Intro");
    }

    public void Update()
    {
        if (currentGameState == EGameState.Play || currentGameState == EGameState.Map)
        {
            cameraController.CheckLevelZones();
        }
        if (currentGameState == EGameState.Play && KobotosReady && kobotos.Count > 1)
        {
            UpdateCreatureSelection();
        }
        if (currentGameState == EGameState.Play && KobotosReady && Input.GetKeyDown(KeyCode.Space)
            && availableAttachments.Contains(EAttachmentType.Jetpack))
        {
            JetpackButtonPressed();
        }
    }


    // On levels with more than one creature, Tab or tapping a creature picks which one the tool
    // buttons (and the camera) apply to. Tilting still moves every creature, as in the original.
    void UpdateCreatureSelection()
    {
        // Once the selected creature is home, the buttons go to one that is still out.
        bool rescued = selectedKoboto != null && selectedKoboto.currentState == KobotoState.Rescued;
        if (rescued || Input.GetKeyDown(KeyCode.Tab))
        {
            int start = Mathf.Max(0, kobotos.IndexOf(selectedKoboto));
            for (int i = 1; i <= kobotos.Count; i++)
            {
                Koboto next = kobotos[(start + i) % kobotos.Count];
                if (next != null && next.currentState == KobotoState.Alive)
                {
                    SelectKoboto(next);
                    break;
                }
            }
        }
        ReadPresses();
    }

    // How near a creature's middle a tap must be, in HUD units (the canvas is 2208 wide): about a
    // fingertip on a phone, where the creatures are much smaller than that.
    const float tapRadius = 150f;
    const float tapTime = 0.3f;
    const int mouseId = -1;

    // Presses near a creature that is not selected, where holding would steer.
    struct CreaturePress {
        public Koboto koboto;
        public Vector2 position;
        public float time;
    }
    readonly Dictionary<int, CreaturePress> creaturePresses = new Dictionary<int, CreaturePress>();

    // Looks at every finger: the mouse only follows the first one, which may be steering.
    void ReadPresses()
    {
        if (SettingsScreen.IsOpen)
        {
            creaturePresses.Clear();
            return;
        }
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            if (touch.phase == TouchPhase.Began) PressStarted(touch.fingerId, touch.position);
            else if (touch.phase == TouchPhase.Ended) PressEnded(touch.fingerId, touch.position);
            else if (touch.phase == TouchPhase.Canceled) creaturePresses.Remove(touch.fingerId);
        }
        if (Input.touchCount == 0)
        {
            if (Input.GetMouseButtonDown(0)) PressStarted(mouseId, Input.mousePosition);
            if (Input.GetMouseButtonUp(0)) PressEnded(mouseId, Input.mousePosition);
        }
    }

    // Selects a creature at once, except where holding steers (SideControls): there it waits to see
    // whether the press is a tap. Public for tests, as is PressEnded.
    public void PressStarted(int id, Vector2 position)
    {
        creaturePresses.Remove(id);
        if (IsOverControl(position)) return;
        Koboto koboto = CreatureAt(position);
        if (koboto == null || koboto == selectedKoboto) return;
        if (SideControls.Steers(position))
        {
            creaturePresses[id] = new CreaturePress { koboto = koboto, position = position, time = Time.unscaledTime };
        }
        else
        {
            SelectKoboto(koboto);
        }
    }

    public void PressEnded(int id, Vector2 position)
    {
        CreaturePress press;
        if (!creaturePresses.TryGetValue(id, out press)) return;
        creaturePresses.Remove(id);
        UIGame hud = GameManager.Instance.gameUI;
        if (Time.unscaledTime - press.time > tapTime
            || Vector2.Distance(hud.FromScreen(position), hud.FromScreen(press.position)) > tapRadius) return;
        if (press.koboto != null && press.koboto.currentState == KobotoState.Alive) SelectKoboto(press.koboto);
    }

    // The living creature nearest to a position on the screen, if a finger there would touch it.
    Koboto CreatureAt(Vector2 position)
    {
        UIGame hud = GameManager.Instance.gameUI;
        Vector2 point = hud.FromScreen(position);
        Koboto nearest = null;
        float nearestDistance = float.MaxValue;
        foreach (Koboto koboto in kobotos)
        {
            Vector2 centre;
            float radius;
            if (!hud.Locate(koboto, out centre, out radius)) continue;
            float distance = Vector2.Distance(point, centre);
            if (distance > Mathf.Max(tapRadius, radius * 1.5f) || distance >= nearestDistance) continue;
            nearest = koboto;
            nearestDistance = distance;
        }
        return nearest;
    }

    static readonly List<RaycastResult> controlHits = new List<RaycastResult>();

    // True over a HUD button or the movement slider, so pressing one does not also pick the
    // creature behind it.
    public static bool IsOverControl(Vector2 screenPosition)
    {
        if (EventSystem.current == null) return false;
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = screenPosition }, controlHits);
        foreach (RaycastResult hit in controlHits)
        {
            if (hit.gameObject.GetComponentInParent<Selectable>() != null || hit.gameObject.GetComponentInParent<TouchSlider>() != null)
            {
                return true;
            }
        }
        return false;
    }

    // Several objects can share a tag (Level 10's camera has a child 'BlurForeground' also tagged
    // K_GAMECAM), and FindWithTag returns any of them, in an order that differs between the editor
    // and builds. Pick a tagged object that has the component, preferring one in this level's scene.
    T FindTaggedInScene<T>(string tag) where T : Component {
        GameObject[] tagged = GameObject.FindGameObjectsWithTag(tag);
        T fallback = null;
        foreach (GameObject obj in tagged)
        {
            T component = obj.GetComponent<T>();
            if (component == null) continue;
            if (obj.scene == gameObject.scene) return component;
            if (fallback == null) fallback = component;
        }
        if (fallback == null)
        {
            if (tagged.Length == 0)
                Debug.LogError("Level '" + gameObject.scene.name + "' has no object tagged '" + tag + "'");
            else
                Debug.LogError("Level '" + gameObject.scene.name + "': no object tagged '" + tag + "' has a " + typeof(T).Name
                    + " (tagged: " + string.Join(", ", System.Array.ConvertAll(tagged, o => o.name)) + ")");
        }
        return fallback;
    }

    protected override void Init(EGameState gameState) 
    {
        ApplyWorldBackground();

        levelObjects = new List<LevelObjectBase>(GetComponentsInChildren<LevelObjectBase>());

        levelZones = new List<LevelZone>();
        var cameraZones = new List<LevelZoneCameraForbidden>();

        LevelZoneWorld worldZone = null;


        foreach (var zone in GetComponentsInChildren<LevelZone>())
        {
            if (zone is LevelZoneWorld)
            {
                worldZone = zone as LevelZoneWorld;
            }
            else if (zone is LevelZoneCameraForbidden)
            {
                cameraZones.Add(zone as LevelZoneCameraForbidden);
            }
            else
            {
                levelZones.Add(zone);
            }
        }
        if (worldZone == null)
        {
            Debug.LogError("Level '" + gameObject.scene.name + "' has no LevelZoneWorld; the camera bounds cannot be set. Add a LevelZoneWorld under the Level object.");
            return;
        }
        levelBounds = worldZone.GetBounds();
        CloudDrift.StartClouds(gameObject.scene, levelBounds.min.z, levelBounds.max.z, 0.1f);
        FaceBlink.StartBlinking(gameObject.scene);
        CableLine.StartCables(gameObject.scene);
        cameraController.SetCameraForbiddenZones(worldZone, cameraZones);
    }



    protected override void DidEnterGameState (EGameState gameState, EGameState fromState) {
        base.DidEnterGameState (gameState, fromState);

        switch (gameState) {

        case EGameState.Intro:
            ShowIntroStart();
            MusicPlayer.Instance.PlayTrack (musicTrack, true);
            break;

        case EGameState.Play:
            cameraController.CopyPositionFromActive(gameCam);
            float camLerpTime = fromState == EGameState.Intro ? 2f : 0.5f;
            cameraController.LerpToCamera("Game", camLerpTime);
            if (fromState != EGameState.Paused && fromState != EGameState.Map) {
                ResetKobotos ();
            }
            MusicPlayer.Instance.PlayTrack (musicTrack, true);
            if (fromState == EGameState.Map) Sfx.Play(ESound.MapClose);
            break;

        case EGameState.Map:
            mapCam.SetFocus (gameCam.target.position, 30f);
            cameraController.LerpToCamera ("Map", 0.5f);
            MusicPlayer.Instance.PlayTrack (MusicTrack.Pause, false);
            Sfx.Play(ESound.MapOpen);
            break;

        case EGameState.Won:
            cameraController.LerpToCamera("Win", 0.5f);
            MusicPlayer.Instance.PlayTrack (MusicTrack.WinLevel, true);
            break;
        }

    }

    // The level's cameras clear to its world's background colour (GameData), where the world has
    // one. The world comes from the scene's folder (Scenes/World3/...), so a level played on its
    // own or as a test gets it too.
    void ApplyWorldBackground() {
        ProgressManager.ApplyWorldBackground(WorldNumber, gameObject.scene);
    }

    // 0 if the level is not in a world's folder (the tool test level).
    int WorldNumber {
        get {
            if (worldNumber < 0) {
                var match = System.Text.RegularExpressions.Regex.Match(gameObject.scene.path, @"/World(\d+)/");
                worldNumber = match.Success ? int.Parse(match.Groups[1].Value) : 0;
            }
            return worldNumber;
        }
    }
    int worldNumber = -1; // not looked up yet

    // The player has taken wheels off a creature here, so knows about them. Forgotten when the
    // level starts again (a restart or a death).
    bool wheelsTakenOff;

    // Whether to point out the wheels button to a player who is stuck without them (WheelHint):
    // switched per world in GameData, and always on in a level outside the worlds.
    public bool ShowsWheelHint {
        get {
            WorldData world = ProgressManager.GetWorldData(WorldNumber);
            return !wheelsTakenOff && (world == null || world.wheelHint);
        }
    }

    public void SpawnKobotos() {
        wheelsTakenOff = false;
        kobotos = new List<Koboto>();
        kobotoParent = new GameObject("KobotoParent").transform;
        foreach (KobotoSpawnInfo spawnInfo in kobotoSpawnInfo) {
            Koboto koboto = KobotoFactory.SpawnKoboto(spawnInfo.kobotoType, spawnInfo.spawnPoint.position, kobotoParent);
            koboto.SetLevelBounds(levelBounds);
            koboto.SetLevelZones(levelZones);
            kobotos.Add(koboto);
            koboto.SetState(KobotoState.Alive);

            if (availableAttachments.Contains(EAttachmentType.Jetpack))
            {
                koboto.AddAttachment(EAttachmentType.Jetpack);
                var jetpack = koboto.GetAttachment<AttachmentJetpack>(EAttachmentType.Jetpack);
                if (jetpack != null)
                {
                    jetpack.count = startingJetpacks;
                }
            }
        }
        SelectKoboto(kobotos[0]);
        if (ToolCountsChanged != null) {
            ToolCountsChanged();
        }
    }

    public void ResetKobotos() {
        for (int i=kobotos.Count-1; i>=0; i--) {
            Destroy(kobotos[i].gameObject);
        }
        SpawnKobotos(); 
    }

    public void ResetCamera()
    {
        gameCam.Reset();
    }

    public Koboto GetSelectedKoboto()
    {
        return selectedKoboto;
    }

    void SelectKoboto(Koboto koboto) {
        selectedKoboto = koboto;
        Koboto.Events.Trigger(KEventEnum.Selected, koboto);
    }

    public void ToggleAttachmentOnSelectedKoboto(EAttachmentType attachmentType) {
        if (selectedKoboto == null) {
            return;
        }
        bool adding = !selectedKoboto.HasTool(attachmentType);
        if (adding && ToolsLeft(attachmentType) == 0) {
            Sfx.Play(ESound.Error);
            return;
        }
        bool hadWheels = HasWheels(selectedKoboto);
        selectedKoboto.ToggleAttachment(attachmentType);
        Sfx.Play(adding ? ESound.ToolOn : ESound.ToolOff);
        if (hadWheels && !HasWheels(selectedKoboto)) {
            wheelsTakenOff = true;
        }
        if (ToolCountsChanged != null) {
            ToolCountsChanged();
        }
    }

    static bool HasWheels(Koboto koboto) {
        return koboto.HasTool(EAttachmentType.Wheels) || koboto.HasTool(EAttachmentType.DoubleWheels);
    }

    public static event System.Action ToolCountsChanged;

    // How many more creatures can be given this tool; -1 if unlimited.
    public int ToolsLeft(EAttachmentType tool) {
        if (toolLimits == null) return -1;
        ToolLimit limit = toolLimits.Find(l => l.tool == tool);
        if (limit == null) return -1;
        int inUse = 0;
        if (kobotos != null) {
            foreach (var k in kobotos) {
                if (k != null && k.HasTool(tool)) inUse++;
            }
        }
        return Mathf.Max(0, limit.count - inUse);
    }

    public void JetpackButtonPressed()
    {
        if (selectedKoboto != null)
        {
            selectedKoboto.JetpackButtonPressed();
        }
    }
        

    public bool AllKobotosRescued() {
        return KobotosReady && kobotos.TrueForAll((Koboto k) => k.currentState == KobotoState.Rescued);
    }

    public bool AnyKobotoDead() {
        return KobotosReady &&
            !kobotos.TrueForAll((Koboto k) => k.currentState != KobotoState.Dead);
    }

    bool KobotosReady {
        get { return kobotos != null && kobotos.Count > 0;}
    }

   



}

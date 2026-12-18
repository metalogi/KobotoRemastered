using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Creature types. The values are stored in level scenes, so only add to the end.
// Each type's prefab is Resources/Prefabs/Kobotos/<name>; all but TreeGuy are built from it by
// Koboto > Creatures > Build Creature Variants (CreatureSetupTool), using the original creature's model.
public enum EKobotoType {
	TreeGuy,
	Poyo,
	RushtonBlue,
	RushtonYellow,
	RushtonPink,
	Fisheye,
	TvBunnyBlue,
	TvBunnyYellow,
	TvBunnyPink,
	ShoeBox
}

public class KobotoFactory  {
	static Dictionary<EKobotoType, GameObject> templates;

	// The original creature prefab name (Prefabs/Base/<name>, SpawnPoint.coreType) for each type.
	public static readonly Dictionary<string, EKobotoType> OriginalNames = new Dictionary<string, EKobotoType> {
		{ "TreeGuy", EKobotoType.TreeGuy },
		{ "Poyo", EKobotoType.Poyo },
		{ "Rushton-Blue", EKobotoType.RushtonBlue },
		{ "Rushton-Yellow", EKobotoType.RushtonYellow },
		{ "Rushton-Pink", EKobotoType.RushtonPink },
		{ "Fisheye", EKobotoType.Fisheye },
		{ "tvBunny-Blue", EKobotoType.TvBunnyBlue },
		{ "tvBunny-Yellow", EKobotoType.TvBunnyYellow },
		{ "tvBunny-Pink", EKobotoType.TvBunnyPink },
		{ "ShoeBox", EKobotoType.ShoeBox },
	};

	public static GameObject GetTemplate(EKobotoType type) {
		if (templates == null) {
			templates = new Dictionary<EKobotoType, GameObject>();
		}
		GameObject template = null;
		if (!templates.TryGetValue(type, out template) || template == null) {
			template = Resources.Load<GameObject>("Prefabs/Kobotos/" + type.ToString());
			templates[type] = template;
		}
		return template;
	}

	public static Koboto SpawnKoboto(EKobotoType type, Vector3 position, Transform parent) {
		GameObject template = GetTemplate(type);
		if (template == null) {
			Debug.LogError("No prefab for creature type " + type + " (Resources/Prefabs/Kobotos/" + type + "); using TreeGuy. Run Koboto > Creatures > Build Creature Variants.");
			template = GetTemplate(EKobotoType.TreeGuy);
		}
		var kobotoObj = GameObject.Instantiate(template, position, Quaternion.identity, parent);
		return kobotoObj.GetComponent<Koboto>();
	}
}

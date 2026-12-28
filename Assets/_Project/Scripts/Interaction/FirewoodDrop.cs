using UnityEngine;

/// <summary>
/// A few more logs to pick up, laid out at runtime as copies of the yard's own (same look, same item). Each has a name
/// of its own, so the save knows which of them were taken.
/// </summary>
public class FirewoodDrop
{
    private const string TemplatePrefix = "Pickup_YardWood_";
    private const string BarnStackName = "/SetDressing/Dress_Barn_Firewood";
    private const float Spacing = 0.2f;

    private readonly PickupItem[] _logs;

    public bool Shown { get; private set; }

    private FirewoodDrop(PickupItem[] logs) => _logs = logs;

    /// <summary>On the ground outside, between the yard door and the woodpile. Null when the scene has no logs to copy.</summary>
    public static FirewoodDrop ByTheYardDoor(int count)
    {
        PickupItem template = Template();
        if (template == null) return null;
        PickupItem[] logs = new PickupItem[count];
        for (int i = 0; i < count; i++)
        {
            Vector3 at = HouseMap.ToWorld(new Vector3(-0.5f, 0f, 7f)) + Vector3.forward * (i * Spacing);
            logs[i] = Copy(template, "Pickup_HeadmanWood_" + i, OnGround(at), i);
        }
        return new FirewoodDrop(logs);
    }

    /// <summary>On top of the stack in the barn. Null when the scene has no stack.</summary>
    public static FirewoodDrop OnTheBarnStack(int count)
    {
        PickupItem template = Template();
        GameObject stack = GameObject.Find(BarnStackName);
        Collider body = stack != null ? stack.GetComponent<Collider>() : null;
        if (template == null || body == null) return null;
        Bounds pile = body.bounds;
        bool alongX = pile.size.x >= pile.size.z;
        PickupItem[] logs = new PickupItem[count];
        for (int i = 0; i < count; i++)
        {
            float offset = (i - (count - 1) * 0.5f) * Spacing;
            Vector3 at = new Vector3(pile.center.x + (alongX ? offset : 0f), pile.max.y + 0.07f, pile.center.z + (alongX ? 0f : offset));
            logs[i] = Copy(template, "Pickup_BarnWood_" + i, at, i);
            // The yard's logs lie along x. On a stack that is long in x they lie across it.
            if (alongX) logs[i].transform.Rotate(Vector3.up, 90f, Space.World);
        }
        return new FirewoodDrop(logs);
    }

    public void Show()
    {
        Shown = true;
        for (int i = 0; i < _logs.Length; i++)
            if (_logs[i] != null && !_logs[i].AlreadyTakenInSave()) _logs[i].gameObject.SetActive(true);
    }

    // Also found when it was taken in an earlier session: the object is then only switched off.
    private static PickupItem Template()
    {
        foreach (PickupItem item in Object.FindObjectsByType<PickupItem>(FindObjectsInactive.Include))
            if (item.name.StartsWith(TemplatePrefix, System.StringComparison.Ordinal)) return item;
        return null;
    }

    private static PickupItem Copy(PickupItem template, string name, Vector3 position, int index)
    {
        // Inactive before anything wakes in it: the copy must not read the save under the template's name.
        bool wasActive = template.gameObject.activeSelf;
        template.gameObject.SetActive(false);
        PickupItem copy = Object.Instantiate(template, template.transform.parent);
        template.gameObject.SetActive(wasActive);
        copy.name = name;
        copy.transform.SetPositionAndRotation(position, template.transform.rotation * Quaternion.Euler(0f, index * 11f - 9f, 0f));
        return copy;
    }

    private static Vector3 OnGround(Vector3 at)
    {
        Vector3 from = at + Vector3.up * 1.4f;
        float y = at.y;
        if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, 2.6f, ~0, QueryTriggerInteraction.Ignore)) y = hit.point.y;
        return new Vector3(at.x, y + 0.07f, at.z);
    }
}

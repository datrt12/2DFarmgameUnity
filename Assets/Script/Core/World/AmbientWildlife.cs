// ============================================================================
// [CHỨC NĂNG]: AmbientWildlife — Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene)
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene) trong dự án FarmGame.
// ============================================================================
using UnityEngine;

public enum AmbientBirdState { Flying, Landing, Foraging, TakingOff, Departing }

/// <summary>Pure scenery: deliberately has no collider, rigidbody, inventory or interaction component.</summary>
[DisallowMultipleComponent]
public sealed class AmbientWildlife : MonoBehaviour
{
    private AmbientWildlifeSpawner owner;
    private SpriteRenderer visual;
    private Vector2 position, target, direction;
    private float speed, age, lifetime, rest, animationTime, phase;
    private bool departing;
    private bool hasLanding, hopping;
    private Vector2 landingPoint, flightStart, forageOrigin;
    private float birdProgress, forageRemaining, hopLength, facing = 1;
    public AmbientWildlifeSpecies Species { get; private set; }
    public float Age => age;
    public bool IsResting => rest > 0;
    public AmbientBirdState BirdState { get; private set; }
    public Vector2 GroundPosition => position;
    public bool IsHopping => hopping;

    public void Initialize(AmbientWildlifeSpawner spawner, AmbientWildlifeSpecies species,
        Vector2 start, Vector2 heading, float duration)
    {
        owner = spawner;
        Species = species;
        position = target = start;
        direction = heading.normalized;
        if (Mathf.Abs(direction.x) > .001f) facing = Mathf.Sign(direction.x);
        lifetime = Mathf.Max(2, duration);
        speed = Random.Range(species.speed.x, species.speed.y);
        phase = Random.Range(0, Mathf.PI * 2);
        transform.position = start;
        transform.localScale = Vector3.one * species.scale;
        visual = gameObject.AddComponent<SpriteRenderer>();
        visual.sortingLayerName = "NguoiChoi";
        visual.sprite = species.movingFrames[0];
        visual.color = new Color(1, 1, 1, 0);
        if (species.motion == AmbientWildlifeMotion.Ground)
        {
            gameObject.AddComponent<WorldDepthSorting>();
            ChooseTarget(true);
        }
        else visual.sortingOrder = 31000;
        if (species.motion == AmbientWildlifeMotion.Bird)
        {
            BirdState = AmbientBirdState.Flying;
            hasLanding = species.canLand && lifetime > 14 && Random.value < species.landingChance &&
                owner.TryFindBirdLanding(start, direction, out landingPoint);
            if (hasLanding) target = landingPoint + Vector2.up * species.flightHeight;
        }
        Draw();
    }

    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    private void Update() => Simulate(Time.deltaTime);

    public void Simulate(float delta)
    {
        if (Species == null || owner == null || delta <= 0 || float.IsNaN(delta) || float.IsInfinity(delta)) return;
        age += delta;
        if (age >= lifetime) { Destroy(gameObject); return; }
        animationTime += delta;
        if (Species.motion == AmbientWildlifeMotion.Ground)
        {
            if (rest > 0)
            {
                rest -= delta;
                if (rest <= 0) ChooseTarget(false);
            }
            else
            {
                Vector2 next = Vector2.MoveTowards(position, target, speed * delta);
                if (!owner.CanTraverse(position, next)) rest = Random.Range(.5f, 1.2f);
                else
                {
                    if ((next - position).sqrMagnitude > .000001f) direction = (next - position).normalized;
                    position = next;
                    if (Vector2.Distance(position, target) < .03f) rest = Random.Range(.8f, 2.8f);
                }
            }
        }
        else if (Species.motion == AmbientWildlifeMotion.Bird) SimulateBird(delta);
        else
        {
            position += direction * (speed * delta);
            // Once a flying animal has crossed the view, remove it outside the camera.
            if (age > 4 && !owner.ViewRect(3).Contains(position)) departing = true;
        }
        Draw();
        if (departing) Destroy(gameObject);
    }

    private void SimulateBird(float delta)
    {
        Vector2 previous = position;
        switch (BirdState)
        {
            case AmbientBirdState.Flying:
                position = hasLanding ? Vector2.MoveTowards(position, target, speed * delta) : position + direction * (speed * delta);
                if (hasLanding && Vector2.Distance(position, target) < .01f)
                {
                    flightStart = position;
                    birdProgress = animationTime = 0;
                    BirdState = AmbientBirdState.Landing;
                }
                else if (!hasLanding && age > 4 && !owner.ViewRect(3).Contains(position)) departing = true;
                break;
            case AmbientBirdState.Landing:
                if (!owner.IsGroundSafe(landingPoint)) { BeginTakeoff(); break; }
                birdProgress = Mathf.Min(1, birdProgress + delta / Mathf.Max(.2f, Species.landingDuration));
                position = Vector2.Lerp(flightStart, landingPoint, Mathf.SmoothStep(0, 1, birdProgress));
                if (birdProgress >= 1)
                {
                    position = target = forageOrigin = landingPoint;
                    BirdState = AmbientBirdState.Foraging;
                    forageRemaining = Random.Range(Species.forageDuration.x, Species.forageDuration.y);
                    rest = Random.Range(1.2f, 2);
                    animationTime = 0;
                }
                break;
            case AmbientBirdState.Foraging:
                forageRemaining -= delta;
                if (forageRemaining <= 0 || lifetime - age < Species.takeoffDuration + 5 || !owner.IsGroundSafe(position))
                { BeginTakeoff(); break; }
                if (hopping)
                {
                    Vector2 next = Vector2.MoveTowards(position, target, .65f * delta);
                    if (!owner.CanTraverse(position, next)) FinishHop();
                    else
                    {
                        position = next;
                        if (Vector2.Distance(position, target) < .01f) FinishHop();
                    }
                }
                else
                {
                    rest -= delta;
                    if (rest <= 0) ChooseHop();
                }
                break;
            case AmbientBirdState.TakingOff:
                birdProgress = Mathf.Min(1, birdProgress + delta / Mathf.Max(.2f, Species.takeoffDuration));
                position = Vector2.Lerp(flightStart, target, birdProgress * birdProgress);
                if (birdProgress >= 1)
                {
                    BirdState = AmbientBirdState.Departing;
                    direction = new Vector2(facing, .18f).normalized;
                }
                break;
            case AmbientBirdState.Departing:
                position += direction * (speed * delta);
                if (!owner.ViewRect(3).Contains(position)) departing = true;
                break;
        }
        Vector2 movement = position - previous;
        if (Mathf.Abs(movement.x) > .00001f) facing = Mathf.Sign(movement.x);
        if (movement.sqrMagnitude > .000001f && BirdState != AmbientBirdState.Departing) direction = movement.normalized;
        bool grounded = BirdState == AmbientBirdState.Foraging ||
            (BirdState == AmbientBirdState.Landing && birdProgress > .8f) ||
            (BirdState == AmbientBirdState.TakingOff && birdProgress < .2f);
        visual.sortingOrder = grounded ? Mathf.Clamp(Mathf.RoundToInt(-position.y * 100), -30000, 30000) : 31000;
    }

    private void BeginTakeoff()
    {
        hopping = false;
        rest = 0;
        flightStart = position;
        target = position + new Vector2(facing * 2.2f, Species.flightHeight);
        birdProgress = animationTime = 0;
        BirdState = AmbientBirdState.TakingOff;
    }

    private void FinishHop()
    {
        hopping = false;
        rest = Random.Range(1.1f, 2.2f);
        animationTime = 0;
    }

    private void ChooseHop()
    {
        for (int attempt = 0; attempt < 12; attempt++)
        {
            Vector2 candidate = position + new Vector2((Random.value < .5f ? -1 : 1) * Random.Range(.3f, .7f), Random.Range(-.16f, .16f));
            if (Vector2.Distance(candidate, forageOrigin) > 1.5f || !owner.CanTraverse(position, candidate)) continue;
            target = candidate;
            hopLength = Vector2.Distance(position, target);
            hopping = true;
            animationTime = 0;
            return;
        }
        FinishHop();
    }

    private void ChooseTarget(bool entering)
    {
        for (int i = 0; i < 12; i++)
        {
            Vector2 heading = entering && i < 6 ? direction : Random.insideUnitCircle.normalized;
            Vector2 candidate = position + heading * Random.Range(1.2f, 3.5f);
            if (!owner.CanTraverse(position, candidate)) continue;
            target = candidate;
            direction = heading;
            return;
        }
        rest = 1;
    }

    private void Draw()
    {
        bool idle = IsResting && Species.idleFrames != null && Species.idleFrames.Length > 0;
        var frames = idle ? Species.idleFrames : Species.movingFrames;
        int frame;
        if (Species.motion == AmbientWildlifeMotion.Bird)
        {
            if (BirdState == AmbientBirdState.Landing && HasFrames(Species.landingFrames))
            {
                frames = Species.landingFrames;
                frame = Mathf.Min(frames.Length - 1, (int)(birdProgress * frames.Length));
            }
            else if (BirdState == AmbientBirdState.Foraging)
            {
                frames = hopping && HasFrames(Species.idleFrames) ? Species.idleFrames :
                    HasFrames(Species.foragingFrames) ? Species.foragingFrames : Species.movingFrames;
                frame = (int)(animationTime * (hopping ? 6 : 4)) % frames.Length;
            }
            else
            {
                frames = Species.movingFrames;
                frame = (int)(animationTime * Species.framesPerSecond) % frames.Length;
            }
        }
        else
        {
            frame = (int)(animationTime * (idle ? 3 : Species.framesPerSecond)) % frames.Length;
            if (Mathf.Abs(direction.x) > .001f) facing = Mathf.Sign(direction.x);
        }
        visual.sprite = frames[frame];
        visual.flipX = Species.framesFaceLeft ? facing > 0 : facing < 0;
        float offset = Species.motion == AmbientWildlifeMotion.Butterfly
            ? Mathf.Sin(age * 3.5f + phase) * .28f
            : Species.motion == AmbientWildlifeMotion.Bird && BirdState == AmbientBirdState.Flying ? Mathf.Sin(age * 2 + phase) * .06f : 0;
        if (Species.motion == AmbientWildlifeMotion.Bird)
        {
            // Auto-sliced sprites have different trimmed centers. Align their original
            // 32px cells at the feet, so pecking/wing frames don't jerk the whole body.
            Rect rect = visual.sprite.rect;
            Vector2 anchor = new Vector2(Mathf.Floor(rect.center.x / 32) * 32 + 16, Mathf.Round(rect.yMin / 32) * 32);
            Vector2 adjustment = (rect.center - anchor) * (Species.scale / visual.sprite.pixelsPerUnit);
            if (visual.flipX) adjustment.x = -adjustment.x;
            if (hopping) offset += Mathf.Sin(Mathf.PI * Mathf.Clamp01(1 - Vector2.Distance(position, target) / Mathf.Max(.01f, hopLength))) * .07f;
            transform.position = position + adjustment + Vector2.up * offset;
        }
        else
        transform.position = position + Vector2.up * offset;
        float alpha = Mathf.Min(Mathf.Clamp01(age / .65f), Mathf.Clamp01((lifetime - age) / 1.2f));
        visual.color = new Color(1, 1, 1, alpha);
    }

    private static bool HasFrames(Sprite[] frames)
    {
        if (frames == null || frames.Length == 0) return false;
        foreach (var frame in frames) if (frame == null) return false;
        return true;
    }
}

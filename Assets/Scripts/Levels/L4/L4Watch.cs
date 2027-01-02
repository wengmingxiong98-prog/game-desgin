using System.Collections.Generic;
using UnityEngine;

// Guard and director share sight, sound, doors and last-known-position logic.
public sealed class L4Watch : MonoBehaviour
{
    public bool director;
    public Vector2[] patrol;
    public GameObject keyVisual;
    public bool Trapped { get; private set; }
    public bool Chasing { get; private set; }
    public bool HasKey => keyVisual && keyVisual.activeSelf;
    public Vector2 Feet => transform.position;
    public Vector2 Facing { get; private set; } = Vector2.left;
    L4Level level;
    Rigidbody2D body;
    Animator animator;
    Transform facing;
    string clipName;
    List<Vector2> path;
    Vector2 target, lastSeen, dashDirection;
    int step, stop;
    float repath, standing, interest, windup, dash, recovery, cooldown;
    bool alarm, approachingPanel;
    // Only the boiler alarm uses this speed. Slow down inside the room.
    const float AlarmRunSpeed=12.5f;

    public void InvestigatePanel()
    {
        if (Trapped || approachingPanel) return;
        windup=dash=recovery=cooldown=0;
        Chasing=false;
        alarm=true;
        approachingPanel=director;
        target=director ? level.PanelApproach() : level.Panel.Anchor;
        interest=45;
        standing=repath=0;
    }

    // Only the forward sweep can hit the open panel, never a parallel near miss.
    internal static bool HitsPanel(Vector2 toFront, Vector2 direction, float travel)
    {
        float forward=Vector2.Dot(toFront,direction);
        float lateral=Mathf.Abs(toFront.x*direction.y-toFront.y*direction.x);
        return forward>=0 && forward<=.45f+travel && lateral<=.76f;
    }

    public void Bind(L4Level owner)
    {
        level=owner;
        animator=GetComponent<Animator>();
        body=GetComponent<Rigidbody2D>();
        facing=transform.Find("Facing");
        target=patrol[0];
        standing=2;
    }

    public void Hear(Vector2 point, bool priority=false)
    {
        if (approachingPanel || Trapped || Chasing || (alarm && !priority) || windup>0 || dash>0) return;
        if (!priority && Vector2.Distance(point,Feet)>9) return;
        interest=priority?45:10;
        alarm=priority;
        target=point;
        standing=0;
        repath=0;
    }

    void Animate(string state)
    {
        if (clipName==state) return;
        clipName=state;
        animator.Play(state,0,0);
    }

    void Turn(Vector2 dir, bool chase=false)
    {
        if(dir.sqrMagnitude<.001f) return;
        Facing=dir.normalized;
        if (Mathf.Abs(Facing.x)<.1f) return;
        // All strips face left, including the guard's Guard_Run chase strip (Art2, 12-28).
        var scale=facing.localScale;
        scale.x=-Mathf.Sign(Facing.x);
        facing.localScale=scale;
    }

    public bool Behind(Vector2 point) => !Trapped && HasKey && !Chasing && windup<=0 && dash<=0 &&
        Vector2.Dot((point-Feet).normalized,Facing)<-.3f && (point-Feet).sqrMagnitude<=4;

    public void LoseKey()
    {
        keyVisual.SetActive(false);
        recovery=1;
        Animate(director?"KeyStolen":"Stop");
    }

    public void Trap()
    {
        Trapped=true;
        Chasing=false;
        body.linearVelocity=Vector2.zero;
        Animate("Trapped");
    }

    public void ResetPatrol()
    {
        if(Trapped) return;
        approachingPanel=Chasing=alarm=false;
        body.linearVelocity=Vector2.zero;
        body.position=patrol[0];
        stop=0;
        target=patrol[0];
        windup=dash=interest=recovery=repath=cooldown=0;
        standing=2;
        Animate("Idle");
    }

    void FixedUpdate()
    {
        if (!level || Trapped) return;
        body.linearVelocity=Vector2.zero;
        if (level.Frozen) return;
        float dt=Time.fixedDeltaTime;
        cooldown-=dt;
        if ((recovery-=dt)>0) return;
        var delta=level.Feet-Feet;
        float range=delta.magnitude;
        // Approach down the clear lane before looking back at the player by the box.
        if (approachingPanel && (Feet-target).sqrMagnitude<.36f)
        {
            approachingPanel=false;
            Turn(level.Panel.Anchor-Feet);
            standing=3;
            interest=0;
            alarm=false;
            target=patrol[stop];
            repath=0;
        }
        bool visible=!level.Hidden && range<(level.PowerOff?4.5f:6) &&
            Vector2.Dot(delta.normalized,Facing)>.48f &&
            (!level.Disguised || range<1.25f) && level.Clear(Feet,level.Feet,transform);
        if (approachingPanel)
        {
            if (!level.Hidden && range<.72f) { level.Caught(); return; }
            // Finish entering the room before targeting the player.
            visible=false;
        }
        if (windup>0)
        {
            windup-=dt;
            if (windup<=0) { dash=.88f; Animate("Dash"); }
            return;
        }
        if (dash>0)
        {
            dash-=dt;
            if (!level.Hidden && range<.72f) { level.Caught(); return; }
            if (director && level.PanelOpen && !level.PowerOff &&
                HitsPanel(level.Panel.Anchor-Feet,dashDirection,8*dt) &&
                level.Clear(Feet,level.Panel.Anchor,level.Panel.transform))
            {
                level.Blackout();
                dash=0;
                recovery=2;
                Chasing=alarm=approachingPanel=false;
                interest=standing=repath=0;
                target=patrol[stop];
                Animate("PowerImpact");
            }
            else if (dash<=0 || !level.Grid.Walkable(Feet+dashDirection*.45f))
            {
                dash=0;
                recovery=1;
                Animate("Impact");
            }
            else
            {
                body.linearVelocity=dashDirection*8;

            }
            return;
        }
        if (visible)
        {
            approachingPanel=false;
            if (!Chasing) level.Alert(this);
            Chasing=true;
            alarm=false;
            target=lastSeen=level.Feet;
            interest=6;
            standing=0;
            if(range<.8f) { level.Caught(); return; }
            if (director && cooldown<=0 && range>=2 && range<=5.8f && !level.PowerOff)
            {
                Turn(delta);
                dashDirection=Facing;
                windup=.75f;
                cooldown=6;
                Animate("Windup");
                if(level.PanelOpen) level.ChargeWarning();
                return;
            }
        }
        else if(Chasing)
        {
            Chasing=false;
            target=lastSeen;
            repath=0;
        }

        if ((standing-=dt)>0) { Animate("Idle"); return; }
        if (!approachingPanel && interest>0 && (interest-=dt)<=0) { approachingPanel=alarm=false; target=patrol[stop]; repath=0; }
        if ((repath-=dt)<=0)
        {
            path=level.Grid.Route(Feet,target);
            step=0;
            repath=approachingPanel?.65f:Chasing?.4f:1.6f;
        }
        while (step<path.Count && (path[step]-Feet).sqrMagnitude<.01f) step++;
        if (step==path.Count || (target-Feet).sqrMagnitude<.1f)
        {
            if (Chasing) { Turn(delta); return; }
            // Route may end on the closest reachable tile outside a closed door.
            // Retry from there instead of reporting arrival and returning to patrol.
            if (approachingPanel)
            {
                foreach(var door in level.Doors)
                    if(!door.IsLocked && !door.IsOpen && ((Vector2)door.transform.position-Feet).sqrMagnitude<2.25f)
                        door.TrySetOpen(true);
                Animate("Investigate");
                return;
            }
            if (interest>0) Turn(target-Feet);
            approachingPanel=false;
            interest=0;
            alarm=false;
            stop=(stop+1)%patrol.Length;
            target=patrol[stop];
            standing=3;
            repath=0;
            return;
        }
        Vector2 dir=path[step]-Feet;
        Turn(dir, Chasing);
        foreach(var door in level.Doors)
            if(!door.IsLocked && !door.IsOpen && ((Vector2)door.transform.position-Feet).sqrMagnitude<1.5f &&
                ((Vector2)door.transform.position-path[step]).sqrMagnitude<1.5f)
                door.TrySetOpen(true);
        if (approachingPanel)
        {
            float speed=(target-Feet).sqrMagnitude>4 ? AlarmRunSpeed : 4.5f;
            // Never overshoot a half-tile corner, including on slower physics ticks.
            Animate("Chase");
            body.linearVelocity=dir.normalized*System.Math.Min(speed,dir.magnitude/dt);
            return;
        }
        Animate(Chasing?"Chase":director && level.PowerOff?"FlashlightWalk":"Patrol");
        body.linearVelocity=dir.normalized*(Chasing?2.85f:interest>0?2.2f:1.35f);
    }
}

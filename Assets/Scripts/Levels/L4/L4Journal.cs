using UnityEngine;
using UnityEngine.InputSystem;
using HouseArrest.HUDUI;
using HouseArrest.MenuUI;

// The three notes are story state, not backpack slots. The clock and patrols pause while reading.
internal sealed class L4Journal
{
    static readonly string[] Titles={"Old wardrobe","Tool cabinet","Uniform pocket"};
    static readonly string[] Letters={
        "On my first night here, I also tried running straight for the main gate. You can probably guess how that ended. Later I worked it out: the director runs faster than anyone, but once he lowers his head and charges, he can't turn.\n\nThere's a metal box in the boiler room. Its cover only comes off with a crowbar. Go through the tool drawer in the common area. And don't forget to leave yourself room to dodge aside.",
        "Once the lights went out, he had only a flashlight. I put on the spare guard uniform from the laundry locker. He walked right past me in the north corridor.\n\nI threw a pebble ahead of him. He stopped to look. That's when I saw the key to the isolation cell hanging from his belt.",
        "I spent three days counting cracks in the cell wall. Its lock is on the outside. After I stole his key, I tossed a stone to the back of the cell. I waited until both his feet crossed the threshold, then locked him in.\n\nHis access card slid under the door. I picked it up, but there was still another guard at the gate. Don't rush."
    };
    readonly bool[] found=new bool[3];
    int page=-1, count;
    float previousScale;
    bool result, navigating;
    LevelRatingRules.Result score;
    string exit;
    public bool Open => page>=0 || result;
    public void Discover(int index)
    {
        if(found[index]) return;
        found[index]=true;
        count++;
        LevelHUDBridge.Instance.Notify(index==0?"Old letter picked up. Double-click it in your bag to read.":"Letter found: "+Titles[index]+". Press J to read.",3);
    }

    public bool Found(int index) => found[index];
    // Opens the reading panel on one letter, as J does, and pauses the clock and patrols.
    public void Read(int index)
    {
        if(page>=0 || result || !found[index]) return;
        previousScale=Time.timeScale;
        Time.timeScale=0;
        SearchUIState.InteractionBlocked=true;
        page=index;
    }

    public bool Handle(Keyboard keyboard,bool canOpen)
    {
        if(result) return true;
        if(page>=0)
        {
            if(keyboard!=null && (keyboard.jKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame))
            {
                SearchUIState.MarkModalEscape();
                Close();
            }
            return true;
        }
        if(!canOpen || keyboard==null || !keyboard.jKey.wasPressedThisFrame) return false;
        previousScale=Time.timeScale;
        Time.timeScale=0;
        SearchUIState.InteractionBlocked=true;
        page=System.Array.FindIndex(found,f=>f);
        if(page<0) page=0;
        return true;
    }

    public void Close()
    {
        if(page<0) return;
        page=-1;
        SearchUIState.InteractionBlocked=false;
        Time.timeScale=previousScale;
    }

    public void ShowResult(string way,int captures,float elapsed)
    {
        score=LevelRatingRules.Evaluate(4,count,captures,elapsed,600,elapsed>=600);
        result=true;
        exit=way;
        LevelHUDBridge.Instance.Hud.SetCutsceneState(true);
    }

    public void Draw()
    {
        if(!Open || navigating) return;
        GameUIFont.Apply();
        GUI.depth=-80;
        var matrix=GUI.matrix;
        var color=GUI.color;
        float s=Mathf.Min(Screen.width/1280f,Screen.height/720f);
        GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-1280*s)*.5f,(Screen.height-720*s)*.5f,0),Quaternion.identity,Vector3.one*s);
        var ink=new Color32(65,39,45,255);
        var cream=new Color32(255,235,190,255);
        var gold=new Color32(242,178,83,255);
        void Box(Rect r,Color c) { GUI.color=c; GUI.DrawTexture(r,Texture2D.whiteTexture); GUI.color=Color.white; }
        void Label(Rect r,string text,int size,Color c,TextAnchor alignment=TextAnchor.MiddleLeft)
        {
            var style=new GUIStyle(GUI.skin.label){fontSize=size,alignment=alignment,wordWrap=true};
            style.normal.textColor=c;
            GUI.Label(r,text,style);
        }
        bool Button(Rect r,string text)
        {
            Box(r,r.Contains(Event.current.mousePosition)?gold:cream);
            Label(r,text,20,ink,TextAnchor.MiddleCenter);
            return GUI.Button(r,GUIContent.none,GUIStyle.none);
        }
        Box(new Rect(-1600,-900,4480,2520),new Color(.07f,.04f,.09f,.72f));
        Box(new Rect(245,128,790,464),gold);
        Box(new Rect(249,132,782,456),ink);
        if(result)
        {
            Label(new Rect(290,158,700,54),"L4    /    "+exit.ToUpperInvariant(),32,gold);
            Label(new Rect(290,225,700,60),exit=="Main gate"?"The gate opened. I never looked back.":"The driver finished unloading and drove out of the gate.",23,cream);
            Label(new Rect(290,297,700,60),$"Letters  {count}/3      Caught  {score.Captures}      Time  {LevelRatingRules.FormatClock(score.ElapsedSeconds)}",23,cream);
            Label(new Rect(290,363,700,63),$"{score.TotalPoints} / 9 points      {score.Stars} / 3 stars",27,gold);
            if(Button(new Rect(290,480,330,56),"Go to the party"))
            {
                navigating=true;
                if(score.ElapsedSeconds<600) MissThePartyScreen.OpenPartyEnding();
                else MissThePartyScreen.Open();
            }
            if(Button(new Rect(660,480,330,56),"Go home"))
            {
                navigating=true;
                MenuSceneNavigation.OpenMainMenu();
            }
        }
        else
        {
            Label(new Rect(285,153,560,50),"LETTERS    /    "+count+" of 3",28,gold);
            if(Button(new Rect(859,156,135,42),"Close  Esc")) Close();
            if(page>=0)
            {
                for(int i=0;i<3;i++)
                    if(Button(new Rect(285+i*240,227,226,48),found[i]?Titles[i]:"Undiscovered")) page=i;
                Label(new Rect(285,298,700,260),found[page]?Letters[page]:"Look for notes in the rooms around the centre.",21,cream,TextAnchor.UpperLeft);
            }
        }
        GUI.matrix=matrix;
        GUI.color=color;
    }
}

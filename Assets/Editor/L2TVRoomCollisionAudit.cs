using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;
[InitializeOnLoad]
public static class L2TVRoomCollisionAudit
{
    static L2TVRoomCollisionAudit(){EditorApplication.update+=Tick;}
    static void Tick()
    {
        if(!File.Exists("Temp/L2TVRoomAudit.request")||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        if(EditorApplication.isPlaying){EditorApplication.isPlaying=false;return;}
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete("Temp/L2TVRoomAudit.request");
        Physics2D.SyncTransforms();var sb=new StringBuilder();
        var area=new Bounds(new Vector3(-49,35,0),new Vector3(10,11,1));
        foreach(var c in Object.FindObjectsByType<Collider2D>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            if(c.enabled&&c.gameObject.activeInHierarchy&&!c.isTrigger&&c.bounds.Intersects(area))sb.AppendLine($"{Path(c.transform)} | {c.GetType().Name} | floor {L2Floors.FloorOf(c.transform)} | {c.bounds}");
        var room=GameObject.Find("DadTVRoom");
        foreach(var m in room.GetComponentsInChildren<Tilemap>(true))
        {
            sb.AppendLine($"MAP {Path(m.transform)} {m.cellBounds}");
            if(m.name=="Wall")foreach(var cell in m.cellBounds.allPositionsWithin)if(m.HasTile(cell))sb.AppendLine($"WALL {cell} {m.GetTile(cell).name} {m.GetSprite(cell)?.name} {m.GetCellCenterWorld(cell)}");
        }
        for(float y=38;y>=31.5f;y-=.5f)
        {
            sb.Append($"GRID {y:F1} ");
            for(float x=-52.5f;x<=-45.5f;x+=.5f)
            {
                var hits=Physics2D.OverlapBoxAll(new Vector2(x,y),new Vector2(.6f,1.7f),0).Where(c=>!c.isTrigger&&L2Floors.CountsOn(c,"GF")&&c.GetComponentInParent<L2FrontDoorRoute>()==null).ToArray();
                sb.Append(hits.Length==0?'.':hits.Any(c=>c.GetComponent<CompositeCollider2D>()!=null||c.GetComponent<EdgeCollider2D>()!=null)?'W':'F');
            }
            sb.AppendLine();
        }
        var source=GameObject.Find("GF").transform.Find("PlayerRoom").GetComponentsInChildren<Tilemap>(true).First(m=>m.name=="Wall");
        sb.AppendLine("SOURCE "+source.cellBounds);
        foreach(var cell in source.cellBounds.allPositionsWithin)if(source.HasTile(cell))sb.AppendLine($"SOURCE_TILE {cell} {source.GetTile(cell).name}");
        File.WriteAllText("Logs/L2TVRoomAudit.txt",sb.ToString());
    }
    static string Path(Transform t)=>t.parent==null?t.name:Path(t.parent)+"/"+t.name;
}

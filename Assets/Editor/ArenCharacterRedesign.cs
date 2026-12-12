using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LostKingdom;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace LostKingdom.Editor
{
    /// <summary>Builds a custom mesh based forest adventurer while leaving Aren's gameplay root intact.</summary>
    public static class ArenCharacterRedesign
    {
        const string ScenePath = "Assets/Scenes/MysticForest.unity";
        const string RootPath = "Assets/Generated/MysticForest/Character";
        const string MeshPath = RootPath + "/Meshes";
        const string MaterialPath = RootPath + "/Materials";

        [MenuItem("LostKingdom/Upgrade Aren Character Model")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var player = GameObject.Find("Aren");
            if (!player) { Debug.LogError("Cannot upgrade Aren: player root not found in MysticForest."); return; }
            BuildOn(player.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Aren.prefab");
            if (prefab)
            {
                var contents = PrefabUtility.LoadPrefabContents("Assets/Prefabs/Aren.prefab");
                try { BuildOn(contents.transform); PrefabUtility.SaveAsPrefabAsset(contents, "Assets/Prefabs/Aren.prefab"); }
                finally { PrefabUtility.UnloadPrefabContents(contents); }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Aren redesigned with a custom mesh outfit, face, cloak, pack, boots, gloves and accessory details. CharacterController and PlayerMovement were preserved.");
        }

        public static void BuildOn(Transform player)
        {
            if (!player) return;
            EnsureFolder("Assets", "Generated"); EnsureFolder("Assets/Generated", "MysticForest");
            EnsureFolder("Assets/Generated/MysticForest", "Character");
            EnsureFolder(RootPath, "Meshes"); EnsureFolder(RootPath, "Materials");

            foreach (Transform child in player.Cast<Transform>().ToArray())
            {
                // Keep any gameplay child that owns colliders or behaviours; this pass only replaces visuals.
                if (child.GetComponentsInChildren<Collider>(true).Length > 0 || child.GetComponentsInChildren<MonoBehaviour>(true).Length > 0)
                    continue;
                UnityEngine.Object.DestroyImmediate(child.gameObject);
            }

            Material wool = MaterialAsset("Forest wool", new Color(.16f, .24f, .19f), .17f, "Aren wool weave albedo.asset", true);
            Material cloakMat = MaterialAsset("Weather cloak", new Color(.18f, .255f, .20f), .14f, "Aren wool weave albedo.asset", true);
            Material leather = MaterialAsset("Oiled leather", new Color(.22f, .11f, .055f), .2f, "Aren leather grain albedo.asset", true);
            Material pants = MaterialAsset("Trail trousers", new Color(.14f, .17f, .14f), .16f, "Aren wool weave albedo.asset", true);
            Material lining = MaterialAsset("Cloak lining", new Color(.3f, .145f, .075f), .16f, "Aren wool weave albedo.asset", true);
            Material brass = MaterialAsset("Antique brass", new Color(.56f, .36f, .12f), .5f, null, false);
            Material skin = MaterialAsset("Warm skin", new Color(.70f, .47f, .32f), .22f, null, false);
            Material hair = MaterialAsset("Chestnut hair", new Color(.12f, .047f, .023f), .18f, null, false);
            Material eyeWhite = MaterialAsset("Eye ivory", new Color(.68f, .59f, .45f), .25f, null, false);
            Material iris = MaterialAsset("Dark hazel eyes", new Color(.08f, .045f, .025f), .2f, null, false);
            Material flask = MaterialAsset("Enamel flask", new Color(.12f, .27f, .25f), .44f, null, false);
            SetFloat(cloakMat,"_Cull",(float)CullMode.Off);

            var presentation = NewChild(player, "Aren Character Presentation");
            presentation.localPosition = Vector3.zero;
            var chest = NewChild(presentation, "Tailored adventurer jacket"); chest.localPosition = new Vector3(0, 1.05f, 0);
            AddMesh(chest, "Fitted wool doublet", MakeLoft(new[] {
                new Ring(-.36f,.235f,.155f,0), new Ring(-.23f,.275f,.175f,0), new Ring(-.02f,.315f,.19f,0),
                new Ring(.20f,.365f,.205f,0), new Ring(.31f,.33f,.185f,0), new Ring(.38f,.245f,.15f,0)
            }, 32), wool);

            // Neck, sculpted face and hair are custom meshes, not Unity primitive meshes.
            AddMesh(presentation, "Neck", MakeLoft(new[] { new Ring(-.08f,.09f,.085f,0), new Ring(0,.105f,.09f,0), new Ring(.16f,.10f,.09f,0) }, 24), skin, new Vector3(0,1.43f,0));
            var head = NewChild(presentation, "Face and head"); head.localPosition = new Vector3(0,1.64f,.025f);
            AddMesh(head, "Sculpted face", MakeLoft(new[] {
                new Ring(-.19f,.055f,.075f,0), new Ring(-.14f,.105f,.11f,0), new Ring(-.04f,.145f,.127f,0),
                new Ring(.08f,.15f,.128f,-.004f), new Ring(.16f,.125f,.112f,-.012f), new Ring(.205f,.045f,.05f,-.02f)
            }, 28), skin);
            AddMesh(head, "Swept hair crown", MakeHairCap(), hair);
            AddMesh(head, "Hood shell", MakeHood(), cloakMat);
            AddMesh(head, "Nose", MakeEllipsoid(new Vector3(0,-.055f,.131f), new Vector3(.035f,.055f,.05f), 14, 18), skin);
            AddMesh(head, "Left ear", MakeEllipsoid(new Vector3(-.15f,-.005f,-.005f), new Vector3(.035f,.07f,.045f), 12, 16), skin);
            AddMesh(head, "Right ear", MakeEllipsoid(new Vector3(.15f,-.005f,-.005f), new Vector3(.035f,.07f,.045f), 12, 16), skin);
            AddMesh(head, "Left eye", MakeEllipsoid(new Vector3(-.062f,.005f,.111f), new Vector3(.028f,.019f,.018f), 10, 16), eyeWhite);
            AddMesh(head, "Right eye", MakeEllipsoid(new Vector3(.062f,.005f,.111f), new Vector3(.028f,.019f,.018f), 10, 16), eyeWhite);
            AddMesh(head, "Left iris", MakeEllipsoid(new Vector3(-.062f,.004f,.127f), new Vector3(.012f,.014f,.008f), 10, 14), iris);
            AddMesh(head, "Right iris", MakeEllipsoid(new Vector3(.062f,.004f,.127f), new Vector3(.012f,.014f,.008f), 10, 14), iris);
            AddMesh(head, "Left brow", MakeTube(new[] { new Vector3(-.103f,.045f,.114f), new Vector3(-.064f,.055f,.12f), new Vector3(-.025f,.045f,.114f) }, new[] { .012f,.014f,.01f }, 8), hair);
            AddMesh(head, "Right brow", MakeTube(new[] { new Vector3(.025f,.045f,.114f), new Vector3(.064f,.055f,.12f), new Vector3(.103f,.045f,.114f) }, new[] { .01f,.014f,.012f }, 8), hair);
            AddMesh(head, "Sideburn left", MakeEllipsoid(new Vector3(-.125f,-.075f,.005f), new Vector3(.034f,.11f,.065f), 12, 16), hair);
            AddMesh(head, "Sideburn right", MakeEllipsoid(new Vector3(.125f,-.075f,.005f), new Vector3(.034f,.11f,.065f), 12, 16), hair);

            var belt = NewChild(presentation, "Utility belt"); belt.localPosition = new Vector3(0,.81f,0);
            AddMesh(belt, "Wrapped leather belt", MakeBelt(.285f,.205f,.047f,.035f,36), leather);
            AddMesh(belt, "Brass belt buckle", MakeEllipsoid(new Vector3(0,0,.211f), new Vector3(.065f,.055f,.024f), 12, 18), brass);
            AddMesh(belt, "Left field pouch", MakeEllipsoid(new Vector3(-.29f,-.03f,.04f), new Vector3(.10f,.15f,.105f), 14, 18), leather);
            AddMesh(belt, "Right field pouch", MakeEllipsoid(new Vector3(.29f,-.03f,.04f), new Vector3(.095f,.14f,.10f), 14, 18), leather);
            AddMesh(belt, "Buckle pin", MakeTube(new[] { new Vector3(-.045f,0,.238f), new Vector3(.045f,0,.238f) }, new[] { .008f,.008f }, 8), brass);

            var cloak = NewChild(presentation, "Split-tail weather cloak"); cloak.localPosition = new Vector3(0,1.48f,-.12f);
            AddMesh(cloak, "Draped cloak panels", MakeCape(), cloakMat);
            AddMesh(cloak, "Copper hem binding", MakeCapeHem(), lining);
            AddMesh(presentation, "Cowl scarf", MakeLoft(new[] { new Ring(-.055f,.15f,.12f,0), new Ring(0,.19f,.14f,0), new Ring(.065f,.16f,.12f,0) }, 28), lining, new Vector3(0,1.44f,.005f));
            AddMesh(presentation, "Cloak clasp", MakeEllipsoid(new Vector3(0,1.47f,.205f), new Vector3(.055f,.065f,.028f), 12, 18), brass);

            // Leg pivots retain the names consumed by PlayerMovement's walk, run and jump poses.
            BuildLeg(player, "Left trouser leg", -.155f, pants, leather, brass);
            BuildLeg(player, "Right trouser leg", .155f, pants, leather, brass);
            BuildArm(player, "Left sleeve", -.36f, wool, leather, skin);
            BuildArm(player, "Right sleeve", .36f, wool, leather, skin);

            var pack = NewChild(presentation, "Weatherproof expedition pack"); pack.localPosition = new Vector3(0,1.12f,-.55f);
            AddMesh(pack, "Rounded leather rucksack", MakeLoft(new[] {
                new Ring(-.37f,.20f,.115f,0), new Ring(-.28f,.255f,.15f,0), new Ring(0,.27f,.16f,0),
                new Ring(.27f,.235f,.14f,0), new Ring(.34f,.16f,.10f,0)
            }, 28), leather);
            AddMesh(pack, "Pack top flap", MakeEllipsoid(new Vector3(0,.22f,.012f), new Vector3(.22f,.095f,.04f), 14, 24), lining);
            AddMesh(pack, "Pack back flap and stitched panel", MakeEllipsoid(new Vector3(0,-.02f,-.145f), new Vector3(.205f,.24f,.035f), 16, 24), lining);
            AddMesh(pack, "Bedroll", MakeEllipsoid(new Vector3(0,.38f,-.035f), new Vector3(.32f,.085f,.09f), 16, 24), lining);
            AddMesh(pack, "Bedroll strap left", MakeTube(new[] { new Vector3(-.2f,.31f,-.05f),new Vector3(-.2f,.41f,-.05f) },new[] { .016f,.016f },10), brass);
            AddMesh(pack, "Bedroll strap right", MakeTube(new[] { new Vector3(.2f,.31f,-.05f),new Vector3(.2f,.41f,-.05f) },new[] { .016f,.016f },10), brass);
            AddMesh(presentation, "Left shoulder harness", MakeTube(new[] { new Vector3(-.30f,1.47f,.14f),new Vector3(-.26f,1.33f,.21f),new Vector3(-.20f,1.12f,.205f),new Vector3(-.18f,.91f,.14f) },new[] { .037f,.035f,.034f,.032f },12), leather);
            AddMesh(presentation, "Right shoulder harness", MakeTube(new[] { new Vector3(.30f,1.47f,.14f),new Vector3(.26f,1.33f,.21f),new Vector3(.20f,1.12f,.205f),new Vector3(.18f,.91f,.14f) },new[] { .037f,.035f,.034f,.032f },12), leather);
            AddMesh(presentation, "Harness keeper", MakeEllipsoid(new Vector3(0,1.07f,.234f), new Vector3(.075f,.065f,.03f), 12, 18), brass);
            AddMesh(presentation, "Side flask", MakeFlask(), flask, new Vector3(.34f,1.03f,-.51f));
            AddMesh(presentation, "Flask leather loop", MakeTube(new[] { new Vector3(.30f,1.18f,-.50f),new Vector3(.40f,1.18f,-.50f) },new[] { .022f,.022f },10), leather);

            var motion = player.GetComponent<ArenVisualAnimator>() ?? player.gameObject.AddComponent<ArenVisualAnimator>();
            motion.chest = chest; motion.cloak = cloak; motion.backpack = pack;
            EditorUtility.SetDirty(motion);
        }

        static void BuildLeg(Transform root, string name, float x, Material cloth, Material leather, Material brass)
        {
            var leg = NewChild(root,name); leg.localPosition = new Vector3(x,.82f,0);
            AddMesh(leg,"Tailored trouser leg",MakeTube(new[] { new Vector3(0,0,0),new Vector3(0,-.18f,0),new Vector3(x>0?.015f:-.015f,-.43f,.012f),new Vector3(0,-.70f,.025f) },new[] { .145f,.14f,.115f,.10f },18),cloth);
            AddMesh(leg,"Knee leather reinforcement",MakeEllipsoid(new Vector3(0,-.36f,.018f),new Vector3(.111f,.105f,.11f),14,18),leather);
            AddMesh(leg,"Boot shaft",MakeLoft(new[] { new Ring(-.72f,.105f,.115f,0),new Ring(-.82f,.12f,.14f,.015f),new Ring(-.90f,.13f,.16f,.04f) },20),leather);
            AddMesh(leg,"Boot toe",MakeEllipsoid(new Vector3(0,-.91f,.14f),new Vector3(.14f,.105f,.25f),16,24),leather);
            AddMesh(leg,"Boot sole",MakeEllipsoid(new Vector3(0,-.99f,.13f),new Vector3(.145f,.038f,.24f),14,24),leather);
            AddMesh(leg,"Boot welt",MakeEllipsoid(new Vector3(0,-.955f,.13f),new Vector3(.147f,.023f,.244f),14,24),brass);
            AddMesh(leg,"Gaiter strap",MakeTube(new[] { new Vector3(-.104f,-.79f,.11f),new Vector3(.104f,-.79f,.11f) },new[] { .016f,.016f },10),brass);
        }

        static void BuildArm(Transform root, string name, float x, Material cloth, Material leather, Material skin)
        {
            var arm=NewChild(root,name); arm.localPosition=new Vector3(x,1.39f,0);
            float sign=Mathf.Sign(x);
            AddMesh(arm,"Tailored sleeve",MakeTube(new[] { Vector3.zero,new Vector3(sign*.025f,-.16f,0),new Vector3(sign*.015f,-.32f,.005f),new Vector3(0,-.47f,.02f) },new[] { .13f,.125f,.105f,.085f },18),cloth);
            AddMesh(arm,"Leather bracer",MakeLoft(new[] { new Ring(-.45f,.095f,.098f,.02f),new Ring(-.51f,.10f,.10f,.02f),new Ring(-.59f,.083f,.086f,.02f) },18),leather);
            AddMesh(arm,"Wrist cuff",MakeLoft(new[] { new Ring(-.59f,.088f,.09f,.02f),new Ring(-.63f,.085f,.087f,.02f) },18),leather);
            AddMesh(arm,"Gloved hand",MakeEllipsoid(new Vector3(0,-.70f,.035f),new Vector3(.085f,.105f,.065f),14,18),leather);
            AddMesh(arm,"Thumb",MakeTube(new[] { new Vector3(sign*.06f,-.68f,.04f),new Vector3(sign*.09f,-.73f,.08f) },new[] { .028f,.022f },10),leather);
            AddMesh(arm,"Bracer clasp",MakeEllipsoid(new Vector3(0,-.52f,.113f),new Vector3(.035f,.027f,.012f),10,14),skin);
        }

        static Material MaterialAsset(string name, Color tint, float smoothness, string textureName, bool normal)
        {
            string path=MaterialPath+"/Aren "+name+".mat"; var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader=Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard");
            if(!material){material=new Material(shader){name="Aren "+name};AssetDatabase.CreateAsset(material,path);} else material.shader=shader;
            SetColor(material,"_BaseColor",tint); SetColor(material,"_Color",tint);
            if(material.HasProperty("_Metallic"))material.SetFloat("_Metallic",0);
            if(material.HasProperty("_Smoothness"))material.SetFloat("_Smoothness",smoothness);
            if(material.HasProperty("_Glossiness"))material.SetFloat("_Glossiness",smoothness);
            if(textureName!=null)
            {
                var texture=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Generated/MysticForest/RealisticTreeLibrary/Textures/"+textureName);
                if(texture){if(material.HasProperty("_BaseMap"))material.SetTexture("_BaseMap",texture);if(material.HasProperty("_MainTex"))material.SetTexture("_MainTex",texture);}
            }
            if(normal)
            {
                string normalName=name.Contains("leather")?"Aren leather normal.asset":"Aren wool normal.asset";
                var normalMap=GetNormalMap(normalName,name.Contains("leather"));
                if(material.HasProperty("_BumpMap")){material.SetTexture("_BumpMap",normalMap);material.SetFloat("_BumpScale",.18f);material.EnableKeyword("_NORMALMAP");}
            }
            material.enableInstancing=true; EditorUtility.SetDirty(material); return material;
        }

        static Texture2D GetNormalMap(string fileName,bool leather)
        {
            string path=RootPath+"/Textures/"+fileName; var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path); if(tex)return tex;
            EnsureFolder(RootPath,"Textures"); const int size=128; tex=new Texture2D(size,size,TextureFormat.RGBA32,true,true){name=fileName.Replace(".asset",string.Empty),wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=8};
            var colors=new Color[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float u=x/(float)size,v=y/(float)size;
                float h=leather?Mathf.PerlinNoise(u*34f,v*10f)*.10f+Mathf.PerlinNoise(u*91f,v*73f)*.025f:Mathf.Sin(x*Mathf.PI*.5f)*.025f+Mathf.Sin(y*Mathf.PI*.5f)*.025f+Mathf.PerlinNoise(u*37f,v*43f)*.025f;
                float hx=leather?Mathf.PerlinNoise((u+.01f)*34f,v*10f)*.10f+Mathf.PerlinNoise((u+.01f)*91f,v*73f)*.025f:Mathf.Sin((x+1)*Mathf.PI*.5f)*.025f+Mathf.Sin(y*Mathf.PI*.5f)*.025f+Mathf.PerlinNoise((u+.01f)*37f,v*43f)*.025f;
                float hy=leather?Mathf.PerlinNoise(u*34f,(v+.01f)*10f)*.10f+Mathf.PerlinNoise(u*91f,(v+.01f)*73f)*.025f:Mathf.Sin(x*Mathf.PI*.5f)*.025f+Mathf.Sin((y+1)*Mathf.PI*.5f)*.025f+Mathf.PerlinNoise(u*37f,(v+.01f)*43f)*.025f;
                Vector3 n=new Vector3((h-hx)*2.5f,(h-hy)*2.5f,1).normalized;colors[y*size+x]=new Color(n.x*.5f+.5f,n.y*.5f+.5f,n.z*.5f+.5f,1);
            }
            tex.SetPixels(colors);tex.Apply(true,false);AssetDatabase.CreateAsset(tex,path);return tex;
        }

        static void AddMesh(Transform parent,string name,Mesh source,Material material,Vector3 localPosition=default)
        {
            var go=NewChild(parent,name);go.localPosition=localPosition;go.gameObject.layer=parent.gameObject.layer;
            var filter=go.gameObject.AddComponent<MeshFilter>();filter.sharedMesh=SaveMesh(source,name+".asset");
            var renderer=go.gameObject.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.On;renderer.receiveShadows=true;
        }

        static Mesh SaveMesh(Mesh mesh,string fileName)
        {
            string assetName="Aren "+fileName;
            mesh.name=Path.GetFileNameWithoutExtension(assetName);
            string path=MeshPath+"/"+assetName;var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(old){EditorUtility.CopySerialized(mesh,old);UnityEngine.Object.DestroyImmediate(mesh);EditorUtility.SetDirty(old);return old;}
            AssetDatabase.CreateAsset(mesh,path);return mesh;
        }

        static Transform NewChild(Transform parent,string name){var go=new GameObject(name);go.layer=parent.gameObject.layer;go.transform.SetParent(parent,false);return go.transform;}
        static void SetColor(Material material,string property,Color color){if(material.HasProperty(property))material.SetColor(property,color);}
        static void SetFloat(Material material,string property,float value){if(material.HasProperty(property))material.SetFloat(property,value);}
        static void EnsureFolder(string parent,string child){string path=parent+"/"+child;if(!AssetDatabase.IsValidFolder(path))AssetDatabase.CreateFolder(parent,child);}

        readonly struct Ring
        {
            public readonly float y,rx,rz,cz;
            public Ring(float y,float rx,float rz,float cz){this.y=y;this.rx=rx;this.rz=rz;this.cz=cz;}
        }
        static Mesh MakeLoft(Ring[] rings,int sides)
        {
            var v=new Vector3[rings.Length*sides+2];var uv=new Vector2[v.Length];var triangles=new List<int>();
            for(int y=0;y<rings.Length;y++)for(int x=0;x<sides;x++){float a=x*Mathf.PI*2/sides;int i=y*sides+x;v[i]=new Vector3(Mathf.Cos(a)*rings[y].rx,rings[y].y,rings[y].cz+Mathf.Sin(a)*rings[y].rz);uv[i]=new Vector2(x/(float)sides,y/(float)(rings.Length-1));}
            int bottom=v.Length-2,top=v.Length-1;v[bottom]=new Vector3(0,rings[0].y,rings[0].cz);v[top]=new Vector3(0,rings[rings.Length-1].y,rings[rings.Length-1].cz);
            for(int y=0;y<rings.Length-1;y++)for(int x=0;x<sides;x++){int a=y*sides+x,b=y*sides+(x+1)%sides,c=a+sides,d=b+sides;triangles.AddRange(new[]{a,c,b,b,c,d});}
            for(int x=0;x<sides;x++){int next=(x+1)%sides;triangles.AddRange(new[]{bottom,next,x});int a=(rings.Length-1)*sides+x,b=(rings.Length-1)*sides+next;triangles.AddRange(new[]{top,a,b});}
            return FinishMesh(v,uv,triangles.ToArray());
        }

        static Mesh MakeEllipsoid(Vector3 center,Vector3 radii,int rings,int sides)
        {
            var v=new Vector3[(rings+1)*(sides+1)];var uv=new Vector2[v.Length];var tri=new int[rings*sides*6];
            for(int y=0;y<=rings;y++)for(int x=0;x<=sides;x++){float lat=-Mathf.PI*.5f+Mathf.PI*y/rings,lon=Mathf.PI*2*x/sides;int i=y*(sides+1)+x;v[i]=center+new Vector3(Mathf.Cos(lat)*Mathf.Cos(lon)*radii.x,Mathf.Sin(lat)*radii.y,Mathf.Cos(lat)*Mathf.Sin(lon)*radii.z);uv[i]=new Vector2(x/(float)sides,y/(float)rings);}
            int t=0;for(int y=0;y<rings;y++)for(int x=0;x<sides;x++){int a=y*(sides+1)+x,b=a+1,c=a+sides+1,d=c+1;tri[t++]=a;tri[t++]=c;tri[t++]=b;tri[t++]=b;tri[t++]=c;tri[t++]=d;}
            return FinishMesh(v,uv,tri);
        }

        static Mesh MakeTube(Vector3[] points,float[] radii,int sides)
        {
            int n=points.Length;var v=new Vector3[n*sides+2];var uv=new Vector2[v.Length];var tri=new List<int>();
            for(int i=0;i<n;i++)
            {
                Vector3 tangent=(i==0?points[1]-points[0]:i==n-1?points[n-1]-points[n-2]:points[i+1]-points[i-1]).normalized;
                Vector3 axis=Vector3.Cross(tangent,Vector3.forward).normalized;if(axis.sqrMagnitude<.01f)axis=Vector3.Cross(tangent,Vector3.right).normalized;
                Vector3 side=Vector3.Cross(tangent,axis).normalized;
                for(int j=0;j<sides;j++){float a=j*Mathf.PI*2/sides;int k=i*sides+j;v[k]=points[i]+(axis*Mathf.Cos(a)+side*Mathf.Sin(a))*radii[Mathf.Min(i,radii.Length-1)];uv[k]=new Vector2(j/(float)sides,i/(float)(n-1));}
            }
            int first=v.Length-2,last=v.Length-1;v[first]=points[0];v[last]=points[n-1];
            for(int i=0;i<n-1;i++)for(int j=0;j<sides;j++){int a=i*sides+j,b=i*sides+(j+1)%sides,c=a+sides,d=b+sides;tri.AddRange(new[]{a,c,b,b,c,d});}
            for(int j=0;j<sides;j++){int next=(j+1)%sides;tri.AddRange(new[]{first,j,next});int a=(n-1)*sides+j,b=(n-1)*sides+next;tri.AddRange(new[]{last,b,a});}
            return FinishMesh(v,uv,tri.ToArray());
        }

        static Mesh MakeBelt(float rx,float rz,float halfHeight,float tube,int sides)
        {
            const int cross=8;var v=new Vector3[sides*cross];var uv=new Vector2[v.Length];var tri=new int[sides*cross*6];
            for(int i=0;i<sides;i++)for(int j=0;j<cross;j++){float a=i*Mathf.PI*2/sides,b=j*Mathf.PI*2/cross;int k=i*cross+j;float r=tube*Mathf.Cos(b);v[k]=new Vector3(Mathf.Cos(a)*(rx+r),halfHeight*Mathf.Sin(b),Mathf.Sin(a)*(rz+r));uv[k]=new Vector2(i/(float)sides,j/(float)cross);}
            int t=0;for(int i=0;i<sides;i++)for(int j=0;j<cross;j++){int a=i*cross+j,b=i*cross+(j+1)%cross,c=((i+1)%sides)*cross+j,d=((i+1)%sides)*cross+(j+1)%cross;tri[t++]=a;tri[t++]=c;tri[t++]=b;tri[t++]=b;tri[t++]=c;tri[t++]=d;}
            return FinishMesh(v,uv,tri);
        }

        static Mesh MakeCape()
        {
            const int across=20,rows=12;var v=new Vector3[(across+1)*(rows+1)];var uv=new Vector2[v.Length];var tri=new List<int>();
            for(int y=0;y<=rows;y++)for(int x=0;x<=across;x++)
            {
                float u=x/(float)across,t=y/(float)rows;float width=Mathf.Lerp(.28f,.49f,t);
                float fold=Mathf.Sin(u*Mathf.PI*12f+t*3.2f)*(.012f+.026f*t)+Mathf.Sin(u*Mathf.PI*4f+t)*.012f;
                float hem=Mathf.Sin(u*Mathf.PI*8f)*.025f;
                int k=y*(across+1)+x;v[k]=new Vector3((u-.5f)*2*width,-.02f-t*1.08f+hem,-.03f-t*.40f+fold);uv[k]=new Vector2(u,t);
            }
            for(int y=0;y<rows;y++)for(int x=0;x<across;x++){int a=y*(across+1)+x,b=a+1,c=a+across+1,d=c+1;tri.AddRange(new[]{a,c,b,b,c,d});}
            return FinishMesh(v,uv,tri.ToArray());
        }

        static Mesh MakeCapeHem()
        {
            var points=new Vector3[21];var radii=new float[points.Length];
            for(int i=0;i<points.Length;i++){float u=i/(float)(points.Length-1),w=Mathf.Lerp(.28f,.49f,1);float fold=Mathf.Sin(u*Mathf.PI*12f+3.2f)*.026f+Mathf.Sin(u*Mathf.PI*4f+1)*.012f;points[i]=new Vector3((u-.5f)*2*w,-1.115f+Mathf.Sin(u*Mathf.PI*8f)*.025f,-.03f-.40f+fold);radii[i]=.012f;}
            return MakeTube(points,radii,7);
        }

        static Mesh MakeHairCap()
        {
            const int rings=8,sides=28;var v=new Vector3[(rings+1)*(sides+1)];var uv=new Vector2[v.Length];var tri=new List<int>();
            for(int y=0;y<=rings;y++)for(int x=0;x<=sides;x++){float t=y/(float)rings,lat=t*Mathf.PI*.5f,lon=x/(float)sides*Mathf.PI*2;int k=y*(sides+1)+x;v[k]=new Vector3(Mathf.Cos(lat)*Mathf.Cos(lon)*.157f,.075f+Mathf.Sin(lat)*.145f,Mathf.Cos(lat)*Mathf.Sin(lon)*.132f-.014f);uv[k]=new Vector2(x/(float)sides,t);}
            for(int y=0;y<rings;y++)for(int x=0;x<sides;x++){int a=y*(sides+1)+x,b=a+1,c=a+sides+1,d=c+1;tri.AddRange(new[]{a,c,b,b,c,d});}
            return FinishMesh(v,uv,tri.ToArray());
        }

        static Mesh MakeHood()
        {
            const int rings=8,sides=30;var v=new List<Vector3>();var uv=new List<Vector2>();var tri=new List<int>();
            for(int y=0;y<=rings;y++)for(int x=0;x<=sides;x++)
            {
                float lat=y/(float)rings*Mathf.PI*.5f;
                // Wrap over the back of the skull and leave an open front for the face.
                float lon=Mathf.Lerp(2.50f,Mathf.PI*2f+.64f,x/(float)sides);
                int k=v.Count;v.Add(new Vector3(Mathf.Cos(lat)*Mathf.Cos(lon)*.181f,.01f+Mathf.Sin(lat)*.205f,Mathf.Cos(lat)*Mathf.Sin(lon)*.16f-.055f));uv.Add(new Vector2(x/(float)sides,y/(float)rings));
            }
            for(int y=0;y<rings;y++)for(int x=0;x<sides;x++){int a=y*(sides+1)+x,b=a+1,c=a+sides+1,d=c+1;tri.AddRange(new[]{a,c,b,b,c,d});}
            return FinishMesh(v.ToArray(),uv.ToArray(),tri.ToArray());
        }

        static Mesh MakeFlask()
        {
            return MakeLoft(new[] {new Ring(-.17f,.075f,.075f,0),new Ring(-.13f,.10f,.09f,0),new Ring(0,.10f,.09f,0),new Ring(.13f,.075f,.075f,0),new Ring(.16f,.04f,.045f,0),new Ring(.21f,.035f,.035f,0)},18);
        }

        static Mesh FinishMesh(Vector3[] vertices,Vector2[] uv,int[] triangles)
        {
            var mesh=new Mesh{name="Aren custom character mesh"};if(vertices.Length>ushort.MaxValue)mesh.indexFormat=IndexFormat.UInt32;
            mesh.vertices=vertices;mesh.uv=uv;mesh.triangles=triangles;mesh.RecalculateNormals();mesh.RecalculateBounds();mesh.RecalculateTangents();return mesh;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Attach this to ONE empty GameObject, then press Play.
public class ChristmasScene : MonoBehaviour
{
    [Header("Optional: drag your Blender models here")]
    public GameObject treeModel;
    public GameObject[] giftModels;

    [Header("Optional: an elegant script font for the sign")]
    public Font signFont;

    [Header("Settings")]
    public float glow = 3f;
    public int snowPerSecond = 250;
    public float walkSpeed = 3.5f;
    public float runSpeed = 6f;
    public float jumpHeight = 1f;
    public float lookSpeed = 0.12f;
    public float swayAmount = 1f;      // 0 turns the head sway off
    public float wallRadius = 10f;

    Material baseMaterial;
    Mesh coneMesh, torusMesh;
    CharacterController player;
    float verticalSpeed, stepTime, swayWeight;
    Camera cam;
    float yaw;
    float pitch = 5f;

    readonly Color[] colors = { Color.red, new Color(1f, 0.75f, 0.05f), new Color(0.05f, 1f, 0.2f) };
    readonly List<Material> blinking = new List<Material>();
    readonly List<Color> blinkColors = new List<Color>();

    void Start()
    {
        // Borrow Unity's default material, so this works in URP and Built-in
        GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        baseMaterial = temp.GetComponent<Renderer>().sharedMaterial;
        Destroy(temp);
        coneMesh = MakeCone(24);

        torusMesh = MakeTorus(24, 8, 0.2f);
        BuildSky();
        BuildGround();
        BuildTree();
        BuildGifts();
        BuildNeon();
        BuildSnow();
        BuildSign();
        BuildInscription();
        BuildWalls();
        BuildPlayer();
    }

    void Update()
    {
        // Twinkling lights
        for (int i = 0; i < blinking.Count; i++)
        {
            float pulse = 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(Time.time * 1.5f + i * 1.1f));
            blinking[i].SetColor("_EmissionColor", blinkColors[i] * glow * pulse);
        }

        MovePlayer();
    }

    // ---------- Player ----------

    void BuildPlayer()
    {
        GameObject body = new GameObject("Player");
        body.transform.position = new Vector3(0, 0.1f, -9f);
        player = body.AddComponent<CharacterController>();
        player.height = 1.8f;
        player.radius = 0.35f;
        player.center = new Vector3(0, 0.9f, 0);
        cam.transform.SetParent(body.transform);
        cam.transform.localPosition = new Vector3(0, 1.7f, 0);
        cam.fieldOfView = 65f;
        cam.nearClipPlane = 0.1f;
        LockMouse(true);
    }

    void LockMouse(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    void MovePlayer()
    {
        float x = 0, z = 0;
        bool run, jump, escape, click;
        Vector2 mouse;

#if ENABLE_INPUT_SYSTEM
        Keyboard k = Keyboard.current;
        if (k == null || Mouse.current == null) return;
        if (k.wKey.isPressed) z += 1;
        if (k.sKey.isPressed) z -= 1;
        if (k.dKey.isPressed) x += 1;
        if (k.aKey.isPressed) x -= 1;
        run = k.leftShiftKey.isPressed;
        jump = k.spaceKey.wasPressedThisFrame;
        escape = k.escapeKey.wasPressedThisFrame;
        click = Mouse.current.leftButton.wasPressedThisFrame;
        mouse = Mouse.current.delta.ReadValue();
#else
        if (Input.GetKey(KeyCode.W)) z += 1;
        if (Input.GetKey(KeyCode.S)) z -= 1;
        if (Input.GetKey(KeyCode.D)) x += 1;
        if (Input.GetKey(KeyCode.A)) x -= 1;
        run = Input.GetKey(KeyCode.LeftShift);
        jump = Input.GetKeyDown(KeyCode.Space);
        escape = Input.GetKeyDown(KeyCode.Escape);
        click = Input.GetMouseButtonDown(0);
        mouse = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 10f;
#endif

        if (escape) LockMouse(false);
        if (click) LockMouse(true);
        if (Cursor.lockState == CursorLockMode.Locked)
        {
            yaw += mouse.x * lookSpeed;
            pitch = Mathf.Clamp(pitch - mouse.y * lookSpeed, -80f, 80f);
        }
        player.transform.rotation = Quaternion.Euler(0, yaw, 0);

        // Walking, gravity and jumping
        bool grounded = player.isGrounded;
        if (grounded && verticalSpeed < 0) verticalSpeed = -2f;
        if (grounded && jump) verticalSpeed = Mathf.Sqrt(2f * 15f * jumpHeight);
        verticalSpeed -= 15f * Time.deltaTime;

        Vector3 move = player.transform.rotation * new Vector3(x, 0, z).normalized;
        move *= run ? runSpeed : walkSpeed;
        move.y = verticalSpeed;
        CollisionFlags hit = player.Move(move * Time.deltaTime);
        if ((hit & CollisionFlags.Above) != 0) verticalSpeed = 0;

        // Gentle head sway, only while walking on the ground
        bool walking = grounded && (x != 0 || z != 0);
        swayWeight = Mathf.MoveTowards(swayWeight, walking ? 1 : 0, Time.deltaTime * 4);
        if (walking) stepTime += Time.deltaTime * (run ? 8.5f : 5.8f);
        float amount = swayWeight * swayAmount;
        float side = Mathf.Sin(stepTime) * 0.03f * amount;
        float bob = Mathf.Sin(stepTime * 2) * 0.04f * amount;
        cam.transform.localPosition = new Vector3(side, 1.7f + bob, 0);
        cam.transform.localRotation = Quaternion.Euler(pitch, 0, Mathf.Sin(stepTime) * -0.4f * amount);
    }

    void BuildWalls()
    {
        // 32 invisible walls in a ring, just inside the snow banks
        float width = 2 * Mathf.PI * wallRadius / 32 + 0.3f;
        for (int i = 0; i < 32; i++)
        {
            GameObject wall = new GameObject("Invisible Wall");
            wall.transform.position = Circle(i * 11.25f, wallRadius, 3f);
            wall.transform.rotation = Quaternion.LookRotation(Circle(i * 11.25f, 1, 0));
            wall.AddComponent<BoxCollider>().size = new Vector3(width, 6f, 0.5f);
        }
    }

    // ---------- Scene parts ----------

    void BuildSky()
    {
        cam = Camera.main;
        if (cam == null) cam = new GameObject("Main Camera").AddComponent<Camera>();
        Color night = new Color(0.02f, 0.03f, 0.09f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = night;

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.18f, 0.22f, 0.35f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogColor = night;
        RenderSettings.fogDensity = 0.025f;

        // Turn the sun into soft moonlight
        foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l.type != LightType.Directional) continue;
            l.color = new Color(0.6f, 0.7f, 1f);
            l.intensity = 0.35f;
        }
    }

    void BuildGround()
    {
        Material snow = Mat(new Color(0.85f, 0.9f, 1f));

        // Snow banks around the clearing
        for (int i = 0; i < 40; i++)
        {
            Vector3 p = Circle(i * 9f, Random.Range(11f, 14f), -0.2f);
            Vector3 size = new Vector3(Random.Range(2f, 4f), Random.Range(0.8f, 2f), Random.Range(2f, 4f));
            Shape(PrimitiveType.Sphere, "Snow Bank", p, size, snow);
        }
    }

    float[] baseY = { 0.9f, 2.2f, 3.4f, 4.5f };
    float[] radius = { 2.6f, 2.1f, 1.6f, 1.1f };
    float[] height = { 2.4f, 2.2f, 2.0f, 1.8f };

    // How wide the tree is at height y
    float TreeRadius(float y)
    {
        float r = 0;
        for (int i = 0; i < 4; i++)
        {
            float t = (y - baseY[i]) / height[i];
            if (t >= 0 && t <= 1) r = Mathf.Max(r, radius[i] * (1 - t));
        }
        return r;
    }

    void BuildTree()
    {
        // Keeps the player from walking into the tree
        CapsuleCollider block = new GameObject("Tree Collider").AddComponent<CapsuleCollider>();
        block.radius = 2.2f;
        block.height = 10f;

        PointLight(new Vector3(0, 2.5f, -3.2f), new Color(1f, 0.8f, 0.5f), 8, 3);
        if (treeModel != null)
        {
            Instantiate(treeModel, Vector3.zero, treeModel.transform.rotation);
            return;
        }

        Shape(PrimitiveType.Cylinder, "Trunk", new Vector3(0, 0.6f, 0), new Vector3(0.7f, 0.6f, 0.7f),
              Mat(new Color(0.25f, 0.13f, 0.05f)));
        Material dark = Mat(new Color(0.015f, 0.18f, 0.08f));
        Material leaf = Mat(new Color(0.03f, 0.3f, 0.13f));
        Material white = Mat(new Color(0.9f, 0.95f, 1f));
        Material red = Shiny(new Color(0.8f, 0.02f, 0.03f));
        Material gold = Shiny(new Color(1f, 0.7f, 0.15f));
        Material[] baubles = { red, gold, Shiny(new Color(0.05f, 0.2f, 0.8f)), Shiny(new Color(0.8f, 0.82f, 0.85f)) };

        // Layers of branches with snow on the lowest tips
        for (int tier = 0; tier < 4; tier++)
        {
            Cone("Core", new Vector3(0, baseY[tier], 0), radius[tier] * 0.9f, height[tier], dark);
            for (int row = 0; row < 4; row++)
            {
                float t = row * 0.2f;
                float r = radius[tier] * (1 - t);
                int count = Mathf.RoundToInt(r * 16);
                for (int i = 0; i < count; i++)
                {
                    float deg = i * 360f / count + row * 11;
                    Vector3 p = Circle(deg, r * 0.8f, baseY[tier] + t * height[tier] + 0.1f);
                    Vector3 dir = (Circle(deg, 1, 0) + Vector3.down * 0.3f).normalized;
                    GameObject twig = Cone("Branch", p, 0.17f, 0.6f, i % 2 == 0 ? leaf : dark);
                    twig.transform.rotation = Quaternion.FromToRotation(Vector3.up, dir);
                    if (row == 0 && i % 2 == 0)
                        Shape(PrimitiveType.Sphere, "Snow Tip", p + dir * 0.5f, new Vector3(0.18f, 0.08f, 0.18f), white);
                }
            }

            // Baubles with little gold caps
            int number = 10 - tier * 2;
            for (int i = 0; i < number; i++)
            {
                float y = baseY[tier] + 0.3f + (i % 2) * 0.3f;
                Vector3 p = Circle(i * 360f / number + tier * 25, TreeRadius(y) + 0.22f, y);
                Shape(PrimitiveType.Sphere, "Bauble", p, Vector3.one * 0.27f, baubles[(i + tier) % 4]);
                Shape(PrimitiveType.Cylinder, "Cap", p + Vector3.up * 0.15f, new Vector3(0.09f, 0.03f, 0.09f), gold);
            }
        }

        // Spiral gold bead garland and blinking lights
        for (int i = 0; i < 260; i++)
        {
            float y = Mathf.Lerp(1.2f, 5.9f, i / 260f);
            Vector3 p = Circle(i * 7f, TreeRadius(y) + 0.18f, y);
            Shape(PrimitiveType.Sphere, "Bead", p, Vector3.one * 0.08f, gold);
        }
        Material[] bulbs = new Material[6];
        for (int i = 0; i < 6; i++) bulbs[i] = Neon(colors[i % 3]);
        for (int i = 0; i < 130; i++)
        {
            float y = Mathf.Lerp(1.1f, 6f, i / 130f);
            Vector3 p = Circle(i * 47f, TreeRadius(y) + 0.2f, y);
            Shape(PrimitiveType.Sphere, "Bulb", p, Vector3.one * 0.11f, bulbs[i % 6]);
        }

        // Red bows
        for (int i = 0; i < 8; i++)
        {
            float y = i % 2 == 0 ? 1.9f : 3.3f;
            float deg = i * 45 + 10;
            Bow(Circle(deg, TreeRadius(y) + 0.3f, y), Quaternion.LookRotation(Circle(deg, 1, 0)), 0.8f, red);
        }

        // Five-pointed star
        GameObject star = new GameObject("Star");
        star.transform.position = new Vector3(0, 6.6f, 0);
        star.AddComponent<MeshFilter>().sharedMesh = MakeStar();
        star.AddComponent<MeshRenderer>().sharedMaterial = Neon(colors[1]);
        PointLight(star.transform.position, colors[1], 8, 4);
    }

    void BuildGifts()
    {
        Color[] boxColors = { Color.red, Color.blue, new Color(0.05f, 0.45f, 0.15f), new Color(0.45f, 0.08f, 0.55f), new Color(0.9f, 0.9f, 0.95f) };
        Material gold = Shiny(new Color(1f, 0.72f, 0.18f));
        Material red = Shiny(new Color(0.8f, 0.02f, 0.03f));

        for (int i = 0; i < 14; i++)
        {
            Vector3 p = Circle(i * 360f / 14, Random.Range(2.6f, 3.4f), 0);
            Quaternion turn = Quaternion.Euler(0, Random.Range(0, 90), 0);
            if (giftModels != null && giftModels.Length > 0)
            {
                GameObject model = giftModels[i % giftModels.Length];
                Instantiate(model, p, turn * model.transform.rotation);
                continue;
            }

            float w = Random.Range(0.45f, 0.85f);
            float h = Random.Range(0.35f, 0.75f);
            Material paper = Shiny(boxColors[i % 5]);
            Material ribbon = i % 5 == 4 ? red : gold;
            GameObject box = Shape(PrimitiveType.Cube, "Gift", p + Vector3.up * h / 2, new Vector3(w, h, w), paper, true);
            box.transform.rotation = turn;
            Child(box, new Vector3(0.15f, 1.03f, 1.03f), ribbon);
            Child(box, new Vector3(1.03f, 1.03f, 0.15f), ribbon);

            // Lid and bow
            GameObject lid = Shape(PrimitiveType.Cube, "Lid", p + Vector3.up * h, new Vector3(w * 1.08f, 0.1f, w * 1.08f), paper);
            lid.transform.rotation = turn;
            Child(lid, new Vector3(0.15f, 1.05f, 1.02f), ribbon);
            Child(lid, new Vector3(1.02f, 1.05f, 0.15f), ribbon);
            Bow(p + Vector3.up * (h + 0.1f), turn, w * 1.3f, ribbon);
        }
    }

    // Two loops, a knot and two tails
    void Bow(Vector3 pos, Quaternion turn, float size, Material m)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject loop = MeshObject("Bow Loop", torusMesh, pos + turn * new Vector3(side * 0.13f, 0.07f, 0) * size, m);
            loop.transform.localScale = new Vector3(0.13f, 0.18f, 0.09f) * size;
            loop.transform.rotation = turn * Quaternion.Euler(0, 0, side * 25) * Quaternion.Euler(90, 0, 0);

            GameObject tail = Shape(PrimitiveType.Cube, "Bow Tail", pos + turn * new Vector3(side * 0.11f, 0, -0.11f) * size,
                                    new Vector3(0.09f, 0.025f, 0.3f) * size, m);
            tail.transform.rotation = turn * Quaternion.Euler(0, -side * 40, 0);
        }
        Shape(PrimitiveType.Sphere, "Bow Knot", pos + Vector3.up * 0.04f * size, Vector3.one * 0.13f * size, m);
    }

    // ---------- Writing in the snow ----------

    void BuildInscription()
    {
        // Each letter: its width, then pen strokes as x,y points ('/' lifts the pen)
        string[] letters = {
            "2|0,0 0,2/0,1.6 .5,2 1,1.6 1,0/1,1.6 1.5,2 2,1.6 2,0",                  // m
            "1.3|1.2,1.6 .7,2 .1,1.5 .1,.5 .7,0 1.2,.5/1.2,2 1.2,0",                 // a
            "1.3|1.2,1.6 .7,2 .1,1.5 .1,.5 .7,0 1.2,.5/1.2,3 1.2,0",                 // d
            "1.3|.1,1 1.2,1 1.1,1.7 .65,2 .15,1.6 .1,.6 .5,0 1.2,.3",                // e
            "0.6|",                                                                   // space
            "1.3|.1,3 .1,0/.1,1.5 .7,2 1.2,1.5 1.2,.5 .7,0 .1,.5",                   // b
            "1.3|0,2 .7,0/1.3,2 .3,-1",                                              // y
            "0.6|",                                                                   // space
            "1.5|0,0 0,3/1.5,0 1.5,3/0,1.5 1.5,1.5",                                 // H
            "1.1|1.1,1.8 .5,2 0,1.5 .3,1.1 .9,.9 1.1,.4 .6,0 0,.2",                  // s
            "1.8|.5,0 0,.7 0,2.3 .5,3 1.3,3 1.8,2.3 1.8,.7 1.3,0 .5,0/1.1,.8 1.9,-.2", // Q
            "1.4|0,0 0,3 1,3 1.4,2.5 1.4,2 1,1.5 0,1.5",                             // P
            "1.2|0,0 0,2/0,1.5 .6,2 1.2,1.5 1.2,0"                                   // n
        };
        const float unitX = 0.027f, unitZ = 0.039f, gap = 0.55f;
        var culture = System.Globalization.CultureInfo.InvariantCulture;

        // Turn the letters into line segments
        var starts = new List<Vector2>();
        var ends = new List<Vector2>();
        float pen = 0;
        foreach (string letter in letters)
        {
            string[] parts = letter.Split('|');
            foreach (string stroke in parts[1].Split('/'))
            {
                if (stroke == "") continue;
                Vector2 last = Vector2.zero;
                bool first = true;
                foreach (string point in stroke.Split(' '))
                {
                    string[] xy = point.Split(',');
                    Vector2 next = new Vector2((pen + float.Parse(xy[0], culture)) * unitX,
                                               float.Parse(xy[1], culture) * unitZ);
                    if (!first) { starts.Add(last); ends.Add(next); }
                    last = next;
                    first = false;
                }
            }
            pen += float.Parse(parts[0], culture) + gap;
        }
        float textWidth = (pen - gap) * unitX;

        // The piece of ground that holds the writing, dipping along each segment
        const float cell = 0.004f, border = 0.05f, depth = 0.02f, textZ = -6.5f;
        int nx = Mathf.CeilToInt((textWidth + border * 2) / cell) + 1;
        int nz = Mathf.CeilToInt((4 * unitZ + border * 2) / cell) + 1;
        var vertices = new Vector3[nx * nz];
        var uvs = new Vector2[nx * nz];
        var triangles = new List<int>();
        Texture2D shade = new Texture2D(nx, nz);
        shade.wrapMode = TextureWrapMode.Clamp;

        for (int iz = 0; iz < nz; iz++)
            for (int ix = 0; ix < nx; ix++)
            {
                Vector2 q = new Vector2(ix * cell - border, iz * cell - border - unitZ);
                float nearest = 1f;
                for (int i = 0; i < starts.Count; i++)
                {
                    Vector2 line = ends[i] - starts[i];
                    float t = Mathf.Clamp01(Vector2.Dot(q - starts[i], line) / line.sqrMagnitude);
                    nearest = Mathf.Min(nearest, Vector2.Distance(q, starts[i] + line * t));
                }
                float groove = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.005f, 0.016f, nearest));
                int v = iz * nx + ix;
                vertices[v] = new Vector3(q.x - textWidth / 2, -groove * depth, q.y);
                uvs[v] = new Vector2((float)ix / (nx - 1), (float)iz / (nz - 1));
                shade.SetPixel(ix, iz, Color.Lerp(new Color(0.85f, 0.9f, 1f), new Color(0.25f, 0.35f, 0.55f), groove));

                if (ix < nx - 1 && iz < nz - 1)
                    triangles.AddRange(new[] { v, v + nx, v + 1, v + 1, v + nx, v + nx + 1 });
            }
        shade.Apply();

        Mesh mesh = new Mesh();
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();

        Material m = Mat(Color.white);
        m.mainTexture = shade;
        MeshObject("Ground With Writing", mesh, new Vector3(0, 0, textZ), m);

        // The rest of the ground fits exactly around that piece
        float left = vertices[0].x, right = vertices[nx * nz - 1].x;
        float near = textZ + vertices[0].z, far = textZ + vertices[nx * nz - 1].z;
        Material snow = Mat(new Color(0.85f, 0.9f, 1f));
        GroundPiece(-40, left, -40, 40, snow);
        GroundPiece(right, 40, -40, 40, snow);
        GroundPiece(left, right, -40, near, snow);
        GroundPiece(left, right, far, 40, snow);

        // One flat invisible floor to walk on
        BoxCollider floor = new GameObject("Floor Collider").AddComponent<BoxCollider>();
        floor.center = new Vector3(0, -0.5f, 0);
        floor.size = new Vector3(80, 1, 80);
    }

    void GroundPiece(float x0, float x1, float z0, float z1, Material m)
    {
        Mesh mesh = new Mesh();
        mesh.vertices = new[] { new Vector3(x0, 0, z0), new Vector3(x0, 0, z1), new Vector3(x1, 0, z0), new Vector3(x1, 0, z1) };
        mesh.triangles = new[] { 0, 1, 2, 2, 1, 3 };
        mesh.RecalculateNormals();
        MeshObject("Ground", mesh, Vector3.zero, m);
    }

    // ---------- Sign ----------

    void BuildSign()
    {
        Texture2D tex = DrawText("Merry Christmas");
        float width = 4.2f;
        float high = width * tex.height / tex.width;
        Vector3 center = new Vector3(0, 1.45f, -4.3f);

        Material wood = Mat(new Color(0.07f, 0.03f, 0.02f));
        Shape(PrimitiveType.Cube, "Sign Board", center + Vector3.forward * 0.08f, new Vector3(width + 0.2f, high + 0.1f, 0.1f), wood, true);
        for (int side = -1; side <= 1; side += 2)
            Shape(PrimitiveType.Cylinder, "Sign Post", new Vector3(side * 1.9f, 0.6f, -4.18f), new Vector3(0.14f, 0.6f, 0.14f), wood, true);

        Material m = new Material(Shader.Find("Sprites/Default"));
        m.mainTexture = tex;
        m.color = new Color(1.4f, 1.4f, 1.4f, 1f);
        GameObject quad = Shape(PrimitiveType.Quad, "Sign Text", center, new Vector3(width, high, 1), m);
        quad.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        PointLight(center + Vector3.back * 0.6f, new Color(1f, 0.25f, 0.2f), 3, 1.5f);
    }

    // Draws the words with a white center, red edges and a red glow
    Texture2D DrawText(string words)
    {
        const int size = 130, pad = 40;
        Font font = signFont != null ? signFont : Font.CreateDynamicFontFromOSFont(
            new[] { "Segoe Script", "Snell Roundhand", "Gabriola", "Apple Chancery" }, size);
        font.RequestCharactersInTexture(words, size);

        // Make a readable copy of the font's letter sheet
        Texture source = font.material.mainTexture;
        RenderTexture rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
        Graphics.Blit(source, rt);
        RenderTexture old = RenderTexture.active;
        RenderTexture.active = rt;
        Texture2D sheet = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
        sheet.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
        sheet.Apply();
        RenderTexture.active = old;
        RenderTexture.ReleaseTemporary(rt);

        CharacterInfo c;
        int width = pad * 2;
        foreach (char letter in words)
            if (font.GetCharacterInfo(letter, out c, size)) width += c.advance;
        int high = size * 2;

        float[] text = new float[width * high];
        int pen = pad;
        foreach (char letter in words)
        {
            if (!font.GetCharacterInfo(letter, out c, size)) continue;
            for (int gx = c.minX; gx < c.maxX; gx++)
                for (int gy = c.minY; gy < c.maxY; gy++)
                {
                    int px = pen + gx, py = size * 3 / 4 + gy;
                    if (px < 0 || px >= width || py < 0 || py >= high) continue;
                    float u = (gx - c.minX + 0.5f) / (c.maxX - c.minX);
                    float v = (gy - c.minY + 0.5f) / (c.maxY - c.minY);
                    Vector2 uv = c.uvBottomLeft + (c.uvBottomRight - c.uvBottomLeft) * u + (c.uvTopLeft - c.uvBottomLeft) * v;
                    text[py * width + px] = Mathf.Max(text[py * width + px], sheet.GetPixelBilinear(uv.x, uv.y).a);
                }
            pen += c.advance;
        }

        float[] edge = Spread(text, width, high, 4, true);
        float[] core = Spread(text, width, high, 1, false);
        float[] halo = Blur(Blur(edge, width, high, 12, 1, 0), width, high, 12, 0, 1);

        Color[] pixels = new Color[width * high];
        Color red = new Color(1f, 0.02f, 0.05f);
        for (int i = 0; i < pixels.Length; i++)
        {
            Color col = Color.Lerp(red, Color.white, core[i]);
            col.a = Mathf.Max(edge[i], Mathf.Clamp01(halo[i] * 1.5f));
            pixels[i] = col;
        }
        Texture2D result = new Texture2D(width, high, TextureFormat.RGBA32, true);
        result.wrapMode = TextureWrapMode.Clamp;
        result.SetPixels(pixels);
        result.Apply();
        return result;
    }

    // grow = true makes letters thicker, false makes them thinner
    float[] Spread(float[] src, int w, int h, int r, bool grow)
    {
        float[] result = new float[src.Length];
        for (int y = r; y < h - r; y++)
            for (int x = r; x < w - r; x++)
            {
                float best = src[y * w + x];
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (dx * dx + dy * dy > r * r) continue;
                        float n = src[(y + dy) * w + x + dx];
                        best = grow ? Mathf.Max(best, n) : Mathf.Min(best, n);
                    }
                result[y * w + x] = best;
            }
        return result;
    }

    float[] Blur(float[] src, int w, int h, int r, int stepX, int stepY)
    {
        float[] result = new float[src.Length];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float sum = 0;
                for (int i = -r; i <= r; i++)
                {
                    int nx = Mathf.Clamp(x + i * stepX, 0, w - 1);
                    int ny = Mathf.Clamp(y + i * stepY, 0, h - 1);
                    sum += src[ny * w + nx];
                }
                result[y * w + x] = sum / (r * 2 + 1);
            }
        return result;
    }

    void BuildNeon()
    {
        Material[] neon = { Neon(colors[0]), Neon(colors[1]), Neon(colors[2]) };
        for (int i = 0; i < 30; i++)
        {
            float h = 1f + (i % 4) * 0.4f;
            Vector3 p = Circle(i * 12f, 8.5f, h);
            // A cylinder is 2 units tall, so scale y = half the height
            Shape(PrimitiveType.Cylinder, "Neon Tube", p, new Vector3(0.12f, h, 0.12f), neon[i % 3]);
            if (i % 4 == 0) PointLight(Circle(i * 12f, 8f, 1f), colors[i % 3], 6, 3);
        }

        // Floating neon orbs
        for (int i = 0; i < 90; i++)
        {
            Vector3 p = Circle(Random.Range(0f, 360f), Random.Range(7f, 13f), Random.Range(2.5f, 8f));
            Shape(PrimitiveType.Sphere, "Orb", p, Vector3.one * 0.1f, neon[i % 3]);
        }
    }

    void BuildSnow()
    {
        GameObject go = new GameObject("Snow");
        go.transform.position = new Vector3(0, 12, 0);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = 10f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.25f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1, 1, 1, 0.4f), Color.white);
        main.maxParticles = 4000;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = snowPerSecond;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(35, 0.1f, 35);

        var fall = ps.velocityOverLifetime;
        fall.enabled = true;
        fall.space = ParticleSystemSimulationSpace.World;
        fall.x = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
        fall.y = new ParticleSystem.MinMaxCurve(-1.6f, -0.9f);
        fall.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);

        // Soft, see-through material so each flake looks blurred
        Material flake = new Material(Shader.Find("Sprites/Default"));
        flake.mainTexture = SoftDot(64);

        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sharedMaterial = flake;
        ps.Play();
    }

    // ---------- Helper tools ----------

    // Draws a round white dot that fades out toward its edge
    Texture2D SoftDot(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Vector2 middle = Vector2.one * (size - 1) / 2f;
        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                float d = Vector2.Distance(new Vector2(x, y), middle) / (size / 2f);
                float alpha = Mathf.Pow(Mathf.Clamp01(1 - d), 1.5f);
                tex.SetPixel(x, y, new Color(1, 1, 1, alpha));
            }
        }
        tex.Apply();
        return tex;
    }

    Material Mat(Color c)
    {
        Material m = new Material(baseMaterial);
        m.color = c;
        return m;
    }

    Material Neon(Color c)
    {
        Material m = Mat(c);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c * glow);
        blinking.Add(m);
        blinkColors.Add(c);
        return m;
    }

    Material Shiny(Color c)
    {
        Material m = Mat(c);
        m.SetFloat("_Metallic", 0.4f);
        m.SetFloat("_Smoothness", 0.8f);
        m.SetFloat("_Glossiness", 0.8f);
        return m;
    }

    // Decorations have no collider unless "solid" is true
    GameObject Shape(PrimitiveType type, string objName, Vector3 pos, Vector3 scale, Material m, bool solid = false)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        g.name = objName;
        g.transform.position = pos;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = m;
        if (!solid) Destroy(g.GetComponent<Collider>());
        return g;
    }

    GameObject MeshObject(string objName, Mesh mesh, Vector3 pos, Material m)
    {
        GameObject g = new GameObject(objName);
        g.transform.position = pos;
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        g.AddComponent<MeshRenderer>().sharedMaterial = m;
        return g;
    }

    void Child(GameObject parent, Vector3 scale, Material m)
    {
        GameObject g = Shape(PrimitiveType.Cube, "Ribbon", Vector3.zero, Vector3.one, m);
        g.transform.SetParent(parent.transform, false);
        g.transform.localScale = scale;
    }

    void PointLight(Vector3 pos, Color c, float range, float intensity)
    {
        Light l = new GameObject("Glow Light").AddComponent<Light>();
        l.type = LightType.Point;
        l.transform.position = pos;
        l.color = c;
        l.range = range;
        l.intensity = intensity;
    }

    Vector3 Circle(float degrees, float r, float y)
    {
        float a = degrees * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
    }

    GameObject Cone(string objName, Vector3 pos, float r, float h, Material m)
    {
        GameObject g = MeshObject(objName, coneMesh, pos, m);
        g.transform.localScale = new Vector3(r, h, r);
        return g;
    }

    Mesh MakeTorus(int around, int sides, float thick)
    {
        var v = new List<Vector3>();
        var tri = new List<int>();
        for (int i = 0; i <= around; i++)
            for (int j = 0; j <= sides; j++)
            {
                float b = j * Mathf.PI * 2 / sides;
                v.Add(Circle(i * 360f / around, 1 + thick * Mathf.Cos(b), thick * Mathf.Sin(b)));
            }
        for (int i = 0; i < around; i++)
            for (int j = 0; j < sides; j++)
            {
                int a = i * (sides + 1) + j, n = a + sides + 1;
                tri.AddRange(new[] { a, a + 1, n, n, a + 1, n + 1 });
            }
        Mesh mesh = new Mesh();
        mesh.SetVertices(v);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        return mesh;
    }

    Mesh MakeStar()
    {
        var v = new List<Vector3> { new Vector3(0, 0, -0.15f), new Vector3(0, 0, 0.15f) };
        for (int i = 0; i < 10; i++)
        {
            float a = (90 + i * 36) * Mathf.Deg2Rad;
            float r = i % 2 == 0 ? 0.55f : 0.23f;
            v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0));
        }
        var tri = new List<int>();
        for (int i = 0; i < 10; i++)
        {
            int a = 2 + i, b = 2 + (i + 1) % 10;
            tri.AddRange(new[] { 0, b, a, 1, a, b });
        }
        Mesh mesh = new Mesh();
        mesh.SetVertices(v);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        return mesh;
    }

    Mesh MakeCone(int sides)
    {
        var v = new List<Vector3>();
        var tri = new List<int>();
        for (int i = 0; i < sides; i++)
        {
            Vector3 a = Circle(i * 360f / sides, 1, 0);
            Vector3 b = Circle((i + 1) * 360f / sides, 1, 0);
            v.AddRange(new[] { a, Vector3.up, b, Vector3.zero, a, b });
        }
        for (int i = 0; i < v.Count; i++) tri.Add(i);

        Mesh mesh = new Mesh();
        mesh.SetVertices(v);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        return mesh;
    }
}
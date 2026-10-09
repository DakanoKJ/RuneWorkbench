using System.Collections.Generic;
using RuneWorkbench.Core.Data;
using RuneWorkbench.Core.Runes;
using UnityEditor;
using UnityEngine;

namespace RuneWorkbench.Editor
{
    /// <summary>
    /// Окно записи эталонных рун: руна чертится мышью прямо в редакторе и
    /// сохраняется в ассет RuneData. Вводить координаты руками нереально,
    /// а надевать шлем ради каждого эталона — долго.
    ///
    /// Заодно окно сразу показывает, насколько новая руна похожа на уже
    /// записанные: две близкие руны будут путаться в игре, и лучше узнать
    /// об этом здесь, чем на тестовой сессии в шлеме.
    /// </summary>
    public sealed class RuneRecorderWindow : EditorWindow
    {
        private const float MinPointDistance = 4f;
        private const string DefaultSaveFolder = "Assets/_Project/Data/Runes";

        private readonly List<Vector2> _stroke = new List<Vector2>();
        private readonly List<RuneData> _library = new List<RuneData>();

        private string _runeId = "rune";
        private string _displayName = "Новая руна";
        private float _threshold = 0.8f;
        private bool _rotationInvariant = true;
        private RuneData _overwriteTarget;
        private bool _isDrawing;
        private Vector2 _scroll;

        [MenuItem("Rune Workbench/Запись рун")]
        public static void Open()
        {
            RuneRecorderWindow window = GetWindow<RuneRecorderWindow>();
            window.titleContent = new GUIContent("Запись рун");
            window.minSize = new Vector2(420f, 620f);
            window.Show();
        }

        private void OnEnable()
        {
            ReloadLibrary();
        }

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            EditorGUILayout.LabelField("Начертите руну одним движением", EditorStyles.boldLabel);
            Rect canvas = GUILayoutUtility.GetRect(position.width - 30f, 300f);
            DrawCanvas(canvas);
            HandleInput(canvas);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Точек записано: " + _stroke.Count);

            using (new EditorGUI.DisabledScope(_stroke.Count < 2))
            {
                if (GUILayout.Button("Очистить"))
                {
                    _stroke.Clear();
                }
            }

            EditorGUILayout.Space();
            DrawSimilaritySection();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Сохранение", EditorStyles.boldLabel);
            _runeId = EditorGUILayout.TextField("Идентификатор", _runeId);
            _displayName = EditorGUILayout.TextField("Название", _displayName);
            _threshold = EditorGUILayout.Slider("Порог распознавания", _threshold, 0f, 1f);
            _rotationInvariant = EditorGUILayout.Toggle("Любой угол к столу", _rotationInvariant);
            _overwriteTarget = (RuneData)EditorGUILayout.ObjectField(
                "Перезаписать руну", _overwriteTarget, typeof(RuneData), false);

            using (new EditorGUI.DisabledScope(_stroke.Count < 2))
            {
                if (GUILayout.Button(_overwriteTarget != null ? "Перезаписать эталон" : "Создать ассет руны", GUILayout.Height(30f)))
                {
                    Save();
                }
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawCanvas(Rect canvas)
        {
            EditorGUI.DrawRect(canvas, new Color(0.16f, 0.16f, 0.18f));

            Handles.BeginGUI();
            Handles.color = new Color(0.3f, 0.3f, 0.35f);
            Handles.DrawLine(
                new Vector3(canvas.center.x, canvas.yMin),
                new Vector3(canvas.center.x, canvas.yMax));
            Handles.DrawLine(
                new Vector3(canvas.xMin, canvas.center.y),
                new Vector3(canvas.xMax, canvas.center.y));

            if (_stroke.Count > 1)
            {
                Handles.color = new Color(0.45f, 0.85f, 1f);
                Vector3[] screenPoints = new Vector3[_stroke.Count];
                for (int i = 0; i < _stroke.Count; i++)
                {
                    screenPoints[i] = ToScreen(_stroke[i], canvas);
                }

                Handles.DrawAAPolyLine(3f, screenPoints);

                Handles.color = new Color(0.4f, 1f, 0.5f);
                Handles.DrawSolidDisc(screenPoints[0], Vector3.forward, 4f);
            }

            Handles.EndGUI();
        }

        private void HandleInput(Rect canvas)
        {
            Event current = Event.current;
            if (!canvas.Contains(current.mousePosition) && _isDrawing == false)
            {
                return;
            }

            switch (current.type)
            {
                case EventType.MouseDown when current.button == 0:
                    _stroke.Clear();
                    _isDrawing = true;
                    AddPoint(current.mousePosition, canvas);
                    current.Use();
                    break;

                case EventType.MouseDrag when _isDrawing:
                    AddPoint(current.mousePosition, canvas);
                    current.Use();
                    Repaint();
                    break;

                case EventType.MouseUp when _isDrawing:
                    _isDrawing = false;
                    current.Use();
                    Repaint();
                    break;
            }
        }

        /// <summary>
        /// Пишет точку в координатах холста с осью Y вверх — так же, как их
        /// увидит слой MR, проецируя палец на столешницу.
        /// </summary>
        private void AddPoint(Vector2 mousePosition, Rect canvas)
        {
            Vector2 point = new Vector2(
                mousePosition.x - canvas.xMin,
                canvas.yMax - mousePosition.y);

            if (_stroke.Count > 0 && Vector2.Distance(_stroke[_stroke.Count - 1], point) < MinPointDistance)
            {
                return;
            }

            _stroke.Add(point);
        }

        private Vector3 ToScreen(Vector2 point, Rect canvas)
        {
            return new Vector3(canvas.xMin + point.x, canvas.yMax - point.y, 0f);
        }

        /// <summary>Показывает, с какими уже записанными рунами новая рискует путаться.</summary>
        private void DrawSimilaritySection()
        {
            EditorGUILayout.LabelField("Похожесть на записанные руны", EditorStyles.boldLabel);

            if (GUILayout.Button("Обновить список рун"))
            {
                ReloadLibrary();
            }

            if (_stroke.Count < 2)
            {
                EditorGUILayout.HelpBox("Начертите руну, чтобы сравнить её с библиотекой", MessageType.None);
                return;
            }

            if (_library.Count == 0)
            {
                EditorGUILayout.HelpBox("В проекте пока нет ни одной записанной руны", MessageType.None);
                return;
            }

            Vector2[] candidate = DollarOne.Normalize(_stroke, _rotationInvariant);
            if (candidate == null)
            {
                return;
            }

            for (int i = 0; i < _library.Count; i++)
            {
                RuneData rune = _library[i];
                if (rune == _overwriteTarget)
                {
                    continue;
                }

                Vector2[] template = DollarOne.Normalize(rune.strokePoints, _rotationInvariant);
                if (template == null)
                {
                    continue;
                }

                float score = DollarOne.Score(candidate, template, _rotationInvariant);
                string label = string.Format("{0}: {1:F2}", rune.name, score);

                if (score >= _threshold)
                {
                    EditorGUILayout.HelpBox(label + " — руны будут путаться, начертите иначе", MessageType.Warning);
                }
                else
                {
                    EditorGUILayout.LabelField(label);
                }
            }
        }

        private void ReloadLibrary()
        {
            _library.Clear();

            string[] guids = AssetDatabase.FindAssets("t:RuneData");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                RuneData rune = AssetDatabase.LoadAssetAtPath<RuneData>(path);
                if (rune != null)
                {
                    _library.Add(rune);
                }
            }
        }

        private void Save()
        {
            RuneData target = _overwriteTarget;

            if (target == null)
            {
                if (!AssetDatabase.IsValidFolder(DefaultSaveFolder))
                {
                    Debug.LogErrorFormat("Нет папки {0} — создайте её или выберите руну для перезаписи", DefaultSaveFolder);
                    return;
                }

                target = CreateInstance<RuneData>();
                string path = AssetDatabase.GenerateUniqueAssetPath(DefaultSaveFolder + "/" + _runeId + ".asset");
                AssetDatabase.CreateAsset(target, path);
            }
            else
            {
                Undo.RecordObject(target, "Перезапись эталона руны");
            }

            target.id = _runeId;
            target.displayName = _displayName;
            target.recognitionThreshold = _threshold;
            target.rotationInvariant = _rotationInvariant;
            target.strokePoints.Clear();
            target.strokePoints.AddRange(_stroke);

            EditorUtility.SetDirty(target);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            ReloadLibrary();
            EditorGUIUtility.PingObject(target);
            Debug.LogFormat("Эталон руны сохранён: {0}, точек {1}", AssetDatabase.GetAssetPath(target), _stroke.Count);
        }
    }
}

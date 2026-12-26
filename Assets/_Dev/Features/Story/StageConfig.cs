using UnityEngine;

namespace TinkerTinker.Story
{
    /// <summary>
    /// このシーン（章）の物語データを持つ（シーンの `Story` に付ける。RegisterComponentInHierarchy で注入）。
    /// 物語の表示（StoryPresenter）と結果画面（GameFlowPresenter）の両方が読む。
    /// </summary>
    public sealed class StageConfig : MonoBehaviour
    {
        [SerializeField] StageDefinition _stage;

        [Tooltip("オープニングムービー（第 1 章だけ。初めて始めた時にあらすじの代わりに流す）")]
        [SerializeField] OpeningMovie _openingMovie;

        [Tooltip("エンディングムービー（第 6 章だけ。結果画面の後、スタッフロールの前に流す。無ければ結末の語り）")]
        [SerializeField] OpeningMovie _endingMovie;

        [Tooltip("この章の空（聖骸を葬ったら夜明けへ白ませる）")]
        [SerializeField] TinkerTinker.Field.SkyAtmosphere _sky;

        /// <summary>この章の空（無ければ null）。</summary>
        public TinkerTinker.Field.SkyAtmosphere Sky => _sky;

        public void SetSky(TinkerTinker.Field.SkyAtmosphere sky) => _sky = sky;

        [Tooltip("エリアの緋の澱：地を這う赤い霧の粒の材質（半透明）。無ければエリアの赤は出さない")]
        [SerializeField] Material _dregsFogMaterial;
        [Tooltip("エリアの緋の澱：漂う赤い粒の材質（加算）")]
        [SerializeField] Material _dregsGlowMaterial;

        public Material DregsFogMaterial => _dregsFogMaterial;
        public Material DregsGlowMaterial => _dregsGlowMaterial;

        public void SetDregsMaterials(Material fog, Material glow)
        {
            _dregsFogMaterial = fog;
            _dregsGlowMaterial = glow;
        }

        public OpeningMovie OpeningMovie => _openingMovie;
        public OpeningMovie EndingMovie => _endingMovie;

        /// <summary>組み立てツールから設定する。</summary>
        public void SetOpeningMovie(OpeningMovie movie) => _openingMovie = movie;

        /// <summary>組み立てツールから設定する。</summary>
        public void SetEndingMovie(OpeningMovie movie) => _endingMovie = movie;

        /// <summary>この章のデータ（未設定なら null＝物語の表示は出さず、結果画面は既定の文）。</summary>
        public StageDefinition Stage => _stage;

        public bool HasNextChapter => _stage != null && !string.IsNullOrEmpty(_stage.NextScenePath);
    }
}

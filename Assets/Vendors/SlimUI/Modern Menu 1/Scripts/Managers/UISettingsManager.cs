using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;
using TMPro;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SlimUI.ModernMenu
{
    public class UISettingsManager : MonoBehaviour
    {

        public enum Platform { Desktop, Mobile };
        public Platform platform;

        [Header("VIDEO SETTINGS")]
        public GameObject fullscreentext;
        public GameObject shadowofftextLINE;
        public GameObject shadowlowtextLINE;
        public GameObject shadowhightextLINE;
        public GameObject vsynctext;
        public GameObject texturelowtextLINE;
        public GameObject texturemedtextLINE;
        public GameObject texturehightextLINE;

        [Header("AUDIO SETTINGS")]
        public AudioMixer mainMixer;
        public GameObject musicSlider;
        public GameObject effectSlider;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void ApplySavedVolumesOnBoot()
        {
            AudioMixer mixer = Resources.Load<AudioMixer>("MainMixer");
            if (mixer == null) return;

            mixer.SetFloat("MusicVolume", LinearToDecibels(PlayerPrefs.GetFloat("MusicVolume", 1f)));
            mixer.SetFloat("SFXVolume", LinearToDecibels(PlayerPrefs.GetFloat("SFXVolume", 1f)));
        }

        void Awake()
        {
            if (mainMixer == null)
                mainMixer = Resources.Load<AudioMixer>("MainMixer");
        }

        public void Start()
        {
            float savedMusic = PlayerPrefs.GetFloat("MusicVolume", 1f);
            float savedSfx = PlayerPrefs.GetFloat("SFXVolume", 1f);

            if (musicSlider != null)
            {
                Slider mSlider = musicSlider.GetComponent<Slider>();
                mSlider.SetValueWithoutNotify(Mathf.Lerp(mSlider.minValue, mSlider.maxValue, savedMusic));
            }

            if (effectSlider != null)
            {
                Slider eSlider = effectSlider.GetComponent<Slider>();
                eSlider.SetValueWithoutNotify(Mathf.Lerp(eSlider.minValue, eSlider.maxValue, savedSfx));
            }

            ApplyVolume("MusicVolume", savedMusic);
            ApplyVolume("SFXVolume", savedSfx);

            // check full screen
            if (Screen.fullScreen == true)
            {
                fullscreentext.GetComponent<TMP_Text>().text = "on";
            }
            else if (Screen.fullScreen == false)
            {
                fullscreentext.GetComponent<TMP_Text>().text = "off";
            }

            // check shadow distance/enabled
            if (platform == Platform.Desktop)
            {
                if (PlayerPrefs.GetInt("Shadows") == 0)
                {
                    QualitySettings.shadowCascades = 0;
                    QualitySettings.shadowDistance = 0;
                    shadowofftextLINE.gameObject.SetActive(true);
                    shadowlowtextLINE.gameObject.SetActive(false);
                    shadowhightextLINE.gameObject.SetActive(false);
                }
                else if (PlayerPrefs.GetInt("Shadows") == 1)
                {
                    QualitySettings.shadowCascades = 2;
                    QualitySettings.shadowDistance = 75;
                    shadowofftextLINE.gameObject.SetActive(false);
                    shadowlowtextLINE.gameObject.SetActive(true);
                    shadowhightextLINE.gameObject.SetActive(false);
                }
                else if (PlayerPrefs.GetInt("Shadows") == 2)
                {
                    QualitySettings.shadowCascades = 4;
                    QualitySettings.shadowDistance = 500;
                    shadowofftextLINE.gameObject.SetActive(false);
                    shadowlowtextLINE.gameObject.SetActive(false);
                    shadowhightextLINE.gameObject.SetActive(true);
                }
            }

            // check vsync
            if (QualitySettings.vSyncCount == 0)
            {
                vsynctext.GetComponent<TMP_Text>().text = "off";
            }
            else if (QualitySettings.vSyncCount == 1)
            {
                vsynctext.GetComponent<TMP_Text>().text = "on";
            }

            // check texture quality
            if (PlayerPrefs.GetInt("Textures") == 0)
            {
                QualitySettings.globalTextureMipmapLimit = 2;
                texturelowtextLINE.gameObject.SetActive(true);
                texturemedtextLINE.gameObject.SetActive(false);
                texturehightextLINE.gameObject.SetActive(false);
            }
            else if (PlayerPrefs.GetInt("Textures") == 1)
            {
                QualitySettings.globalTextureMipmapLimit = 1;
                texturelowtextLINE.gameObject.SetActive(false);
                texturemedtextLINE.gameObject.SetActive(true);
                texturehightextLINE.gameObject.SetActive(false);
            }
            else if (PlayerPrefs.GetInt("Textures") == 2)
            {
                QualitySettings.globalTextureMipmapLimit = 0;
                texturelowtextLINE.gameObject.SetActive(false);
                texturemedtextLINE.gameObject.SetActive(false);
                texturehightextLINE.gameObject.SetActive(true);
            }

            if (platform == Platform.Desktop)
            {
                int savedShadows = PlayerPrefs.GetInt("Shadows", 2);
                if (savedShadows == 0) ShadowsOff();
                else if (savedShadows == 1) ShadowsLow();
                else ShadowsHigh();
            }
        }

        public void FullScreen()
        {
            Screen.fullScreen = !Screen.fullScreen;

            if (Screen.fullScreen == true)
            {
                fullscreentext.GetComponent<TMP_Text>().text = "on";
            }
            else if (Screen.fullScreen == false)
            {
                fullscreentext.GetComponent<TMP_Text>().text = "off";
            }
        }

        public void ShadowsOff()
        {
            PlayerPrefs.SetInt("Shadows", 0);
            ApplyUrpShadows(0f, 1);
            shadowofftextLINE.gameObject.SetActive(true);
            shadowlowtextLINE.gameObject.SetActive(false);
            shadowhightextLINE.gameObject.SetActive(false);
        }

        public void ShadowsLow()
        {
            PlayerPrefs.SetInt("Shadows", 1);
            ApplyUrpShadows(75f, 2);
            shadowofftextLINE.gameObject.SetActive(false);
            shadowlowtextLINE.gameObject.SetActive(true);
            shadowhightextLINE.gameObject.SetActive(false);
        }

        public void ShadowsHigh()
        {
            PlayerPrefs.SetInt("Shadows", 2);
            ApplyUrpShadows(500f, 4);
            shadowofftextLINE.gameObject.SetActive(false);
            shadowlowtextLINE.gameObject.SetActive(false);
            shadowhightextLINE.gameObject.SetActive(true);
        }

        static void ApplyUrpShadows(float distance, int cascades)
        {
            UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null)
                urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;

            if (urp != null)
            {
                urp.shadowDistance = distance;
                urp.shadowCascadeCount = Mathf.Clamp(cascades, 1, 4);
            }
        }

        public void MusicSlider()
        {
            if (musicSlider == null) return;
            Slider slider = musicSlider.GetComponent<Slider>();
            float normalized = Mathf.InverseLerp(slider.minValue, slider.maxValue, slider.value);
            PlayerPrefs.SetFloat("MusicVolume", normalized);
            ApplyVolume("MusicVolume", normalized);
        }

        public void EffectSlider()
        {
            if (effectSlider == null) return;
            Slider slider = effectSlider.GetComponent<Slider>();
            float normalized = Mathf.InverseLerp(slider.minValue, slider.maxValue, slider.value);
            PlayerPrefs.SetFloat("SFXVolume", normalized);
            ApplyVolume("SFXVolume", normalized);
        }

        void ApplyVolume(string exposedParam, float normalized)
        {
            if (mainMixer == null)
                mainMixer = Resources.Load<AudioMixer>("MainMixer");

            if (mainMixer != null)
                mainMixer.SetFloat(exposedParam, LinearToDecibels(normalized));
        }

        static float LinearToDecibels(float linear)
        {
            return Mathf.Log10(Mathf.Clamp(linear, 0.0001f, 1f)) * 20f;
        }


        public void vsync()
        {
            if (QualitySettings.vSyncCount == 0)
            {
                QualitySettings.vSyncCount = 1;
                vsynctext.GetComponent<TMP_Text>().text = "on";
            }
            else if (QualitySettings.vSyncCount == 1)
            {
                QualitySettings.vSyncCount = 0;
                vsynctext.GetComponent<TMP_Text>().text = "off";
            }
        }

        public void TexturesLow()
        {
            PlayerPrefs.SetInt("Textures", 0);
            QualitySettings.globalTextureMipmapLimit = 2;
            texturelowtextLINE.gameObject.SetActive(true);
            texturemedtextLINE.gameObject.SetActive(false);
            texturehightextLINE.gameObject.SetActive(false);
        }

        public void TexturesMed()
        {
            PlayerPrefs.SetInt("Textures", 1);
            QualitySettings.globalTextureMipmapLimit = 1;
            texturelowtextLINE.gameObject.SetActive(false);
            texturemedtextLINE.gameObject.SetActive(true);
            texturehightextLINE.gameObject.SetActive(false);
        }

        public void TexturesHigh()
        {
            PlayerPrefs.SetInt("Textures", 2);
            QualitySettings.globalTextureMipmapLimit = 0;
            texturelowtextLINE.gameObject.SetActive(false);
            texturemedtextLINE.gameObject.SetActive(false);
            texturehightextLINE.gameObject.SetActive(true);
        }
    }
}

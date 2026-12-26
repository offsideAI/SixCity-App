using System.Collections.Generic;
using SixCity.Core;
using SixCity.Street;
using SixCity.Vehicle;
using UnityEngine;

namespace SixCity.Audio
{
    /// <summary>Plays the generated sounds in Resources/Audio. A missing file is simply silent.</summary>
    public sealed class AudioDirector : MonoBehaviour
    {
        readonly Dictionary<string, AudioClip> clips = new();
        public bool bay; // water to the north and east, not to the south
        AudioSource oneShot, motor, rotor, tyres, city, wind, water, horn, tram;

        AudioClip Clip(string name)
        {
            if (!clips.TryGetValue(name, out var c)) clips[name] = c = Resources.Load<AudioClip>($"Audio/{name}");
            return c;
        }

        AudioSource Loop(string name)
        {
            var a = gameObject.AddComponent<AudioSource>();
            a.clip = Clip(name); a.loop = true; a.volume = 0; a.playOnAwake = false;
            if (a.clip) a.Play();
            return a;
        }

        void Start()
        {
            oneShot = gameObject.AddComponent<AudioSource>();
            motor = Loop("motor"); rotor = Loop("rotor"); tyres = Loop("tyres"); city = Loop("city"); wind = Loop("wind"); water = Loop("lake"); horn = Loop("horn");
            if (Streetcar.Current)
            {
                tram = Streetcar.Current.sections[0].gameObject.AddComponent<AudioSource>();
                tram.clip = Clip("tram"); tram.loop = true; tram.spatialBlend = 1; tram.minDistance = 7; tram.maxDistance = 120;
                if (tram.clip) tram.Play();
            }
            Game.Sound += Play;
        }

        float Near(Vector3 p) => bay ? Mathf.Max(Mathf.InverseLerp(-350, 80, p.z), Mathf.InverseLerp(1700, 2300, p.x)) : Mathf.InverseLerp(-250, -700, p.z);
        void OnDestroy() => Game.Sound -= Play;
        void Play(string name) { var c = Clip(name); if (c) oneShot.PlayOneShot(c); }

        void Update()
        {
            var cart = Cart.Current;
            if (!cart) return;
            var k = 1 - Mathf.Exp(-6 * Time.deltaTime);
            float v = Mathf.Abs(cart.Speed), air = Mathf.Clamp01(cart.Altitude / 140f), ground = cart.Flying ? 0 : 1;
            motor.volume = Mathf.Lerp(motor.volume, ground * (.05f + .4f * Mathf.Clamp01(v / 11)), k); motor.pitch = .7f + v / 11f * .7f;
            tyres.volume = Mathf.Lerp(tyres.volume, ground * Mathf.Clamp01(v / 11) * .35f, k);
            rotor.volume = Mathf.Lerp(rotor.volume, (1 - ground) * .5f, k); rotor.pitch = .9f + Mathf.Max(cart.Throttle, 0) * .2f;
            wind.volume = Mathf.Lerp(wind.volume, Mathf.Max(air, (1 - ground) * v / 40f) * .5f, k);
            city.volume = Mathf.Lerp(city.volume, (1 - air) * .4f, k);
            water.volume = Mathf.Lerp(water.volume, Near(cart.transform.position) * (1 - air) * .4f, k);
            horn.volume = Controls.Now.horn && Game.CanDrive ? .7f : 0;
            if (tram) tram.volume = .25f + .5f * Mathf.Clamp01(Streetcar.Current.Speed / 8);
        }
    }
}

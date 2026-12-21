using UnityEngine;

namespace Seedverse.Sound
{
    /// <summary>
    /// Déforme la musique en direct, comme si la simulation avait du mal à la jouer : bande qui flotte,
    /// son « basse résolution » et petits bégaiements. Amount = 0 : musique intacte ; 1 : très abîmée.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class GlitchAudioFilter : MonoBehaviour
    {
        /// <summary>Écrit par le jeu, lu par le fil audio.</summary>
        [System.NonSerialized] public volatile float Amount;

        const int Size = 1 << 16; // un peu plus d'une seconde de mémoire
        const int Mask = Size - 1;

        readonly float[] _left = new float[Size], _right = new float[Size];
        int _write, _rate = 48000;
        float _current;
        double _wowPhase, _flutterPhase;
        int _hold;
        float _heldL, _heldR;
        int _stutterLeft, _grain, _grainPos, _grainStart;
        uint _seed = 2463534242;

        void Awake() => _rate = Mathf.Max(8000, AudioSettings.outputSampleRate);

        // Random de Unity est interdit sur le fil audio.
        float NextRandom()
        {
            _seed ^= _seed << 13; _seed ^= _seed >> 17; _seed ^= _seed << 5;
            return (_seed & 0xFFFFFF) / (float)0x1000000;
        }

        void OnAudioFilterRead(float[] data, int channels) => Process(data, channels);

        public void Process(float[] data, int channels)
        {
            float target = Mathf.Clamp01(Amount);
            int right = channels > 1 ? 1 : 0;
            for (int i = 0; i < data.Length; i += channels)
            {
                _left[_write] = data[i];
                _right[_write] = data[i + right];
                _current += (target - _current) * 0.0002f; // jamais de saut brusque
                float a = _current;
                if (a > 0.003f)
                {
                    // Bande qui flotte : on relit la musique avec un retard qui bouge.
                    _wowPhase += 2.0 * System.Math.PI * 0.7 / _rate;
                    _flutterPhase += 2.0 * System.Math.PI * 5.3 / _rate;
                    float delay = a * _rate * (0.006f * (1f + (float)System.Math.Sin(_wowPhase)) + 0.0006f * (1f + (float)System.Math.Sin(_flutterPhase)));

                    // Bégaiement : un petit morceau répété quelques fois.
                    if (_stutterLeft <= 0 && NextRandom() < a * a * 0.9f / _rate)
                    {
                        _grain = (int)(_rate * (0.05f + 0.08f * NextRandom()));
                        _stutterLeft = _grain * (2 + (int)(NextRandom() * 4f));
                        _grainPos = 0;
                        _grainStart = (_write - _grain) & Mask;
                    }

                    float l, r;
                    if (_stutterLeft > 0)
                    {
                        // Bords adoucis pour éviter les claquements.
                        float edge = Mathf.Min(1f, Mathf.Min(_grainPos, _grain - _grainPos) / 96f);
                        int p = (_grainStart + _grainPos) & Mask;
                        l = _left[p] * edge;
                        r = _right[p] * edge;
                        if (++_grainPos >= _grain) _grainPos = 0;
                        _stutterLeft--;
                    }
                    else
                    {
                        int whole = (int)delay;
                        float frac = delay - whole;
                        int p0 = (_write - whole) & Mask, p1 = (_write - whole - 1) & Mask;
                        l = _left[p0] + (_left[p1] - _left[p0]) * frac;
                        r = _right[p0] + (_right[p1] - _right[p0]) * frac;
                    }

                    // Basse résolution : on garde la même valeur plusieurs échantillons de suite.
                    if (--_hold <= 0)
                    {
                        _hold = 1 + (int)(a * a * 13f);
                        _heldL = l;
                        _heldR = r;
                    }
                    float crush = a * 0.7f;
                    data[i] = l + (_heldL - l) * crush;
                    if (right == 1) data[i + 1] = r + (_heldR - r) * crush;
                }
                else _stutterLeft = 0;
                _write = (_write + 1) & Mask;
            }
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace Seedverse.Creatures
{
    /// <summary>
    /// Anime le modèle d'une créature selon sa vitesse réelle : pas alternés, dandinement, petits bonds en courant,
    /// oreilles et queue qui ballottent, clignements, et gestes au repos (brouter, picorer, regarder, se secouer).
    /// Ne déplace jamais la créature elle-même.
    /// </summary>
    public class CreatureVisual : MonoBehaviour
    {
        class Part
        {
            public Transform t;
            public Vector3 pos;
            public Quaternion rot;
            public Vector3 scale;

            public void Set(Vector3 offset, Quaternion rotation)
            {
                t.localPosition = pos + offset;
                t.localRotation = rot * rotation;
            }
        }

        class Leg { public Part part; public float walkOffset, runOffset; }

        enum Gesture { None, Eat, Look, Shake }

        const float Stance = 0.55f; // part du cycle où le pied est posé

        bool _bird;
        Transform _model;
        Part _body, _head, _earL, _earR, _eyeL, _eyeR, _wingL, _wingR, _crest, _tail;
        readonly List<Leg> _legs = new();
        Vector3 _modelRest;

        float _phase, _move, _run, _lean, _lift, _lastHop;
        float _flop, _flopVelocity;
        float _time, _nextBlink, _blink = 1f;
        float _joy = 1f;
        Gesture _gesture;
        float _gestureTime, _gestureLength, _nextGesture, _gestureSide = 1f;

        /// <summary>model contient « Corps » (et ses éléments) et les pattes ; les éléments absents sont ignorés.</summary>
        public void Setup(Transform model, bool bird)
        {
            _model = model;
            _modelRest = model.localPosition;
            _bird = bird;
            _body = Find("Corps");
            _head = Find("Head");
            _earL = Find("EarL"); _earR = Find("EarR");
            _eyeL = Find("EyeL"); _eyeR = Find("EyeR");
            _wingL = Find("WingL"); _wingR = Find("WingR");
            _crest = Find("Crest");
            _tail = Find("Tail");
            // Trot (pattes en diagonale) en marchant, petits bonds avant / arrière en courant.
            AddLeg("LegFL", 0f, 0f); AddLeg("LegBR", 0f, 0.55f); AddLeg("LegFR", 0.5f, 0.1f); AddLeg("LegBL", 0.5f, 0.45f);
            AddLeg("LegL", 0f, 0f); AddLeg("LegR", 0.5f, 0.2f);
            _time = Random.Range(0f, 10f);
            _nextBlink = _time + Random.Range(1f, 4f);
            _nextGesture = _time + Random.Range(1f, 5f);
        }

        Part Find(string partName)
        {
            foreach (var t in _model.GetComponentsInChildren<Transform>())
                if (t.name == partName)
                    return new Part { t = t, pos = t.localPosition, rot = t.localRotation, scale = t.localScale };
            return null;
        }

        void AddLeg(string partName, float walk, float run)
        {
            var part = Find(partName);
            if (part != null) _legs.Add(new Leg { part = part, walkOffset = walk, runOffset = run });
        }

        /// <summary>Bond de joie (repas, récolte).</summary>
        public void Jump()
        {
            _joy = 0f;
            _gesture = Gesture.None;
        }

        /// <summary>Le sol vient de monter ou descendre d'un coup (marche) : le corps suit en douceur.</summary>
        public void AbsorbStep(float heightChange) => _lift = Mathf.Clamp(_lift - heightChange, -1f, 1f);

        /// <param name="speed">Vitesse réelle, en m/s.</param>
        /// <param name="turnRate">Vitesse de rotation, en degrés/s.</param>
        /// <param name="size">Échelle de l'animal (bébé = 0,5).</param>
        public void Tick(float speed, float turnRate, float size, float dt)
        {
            if (_body == null || dt <= 0f) return;
            dt = Mathf.Min(dt, 0.05f);
            _time += dt;

            float v = speed / Mathf.Max(0.1f, size);
            _move = Mathf.MoveTowards(_move, v > 0.08f ? 1f : 0f, dt * 5f);
            _run = Mathf.MoveTowards(_run, Mathf.InverseLerp(1.9f, 4f, v), dt * 3f);

            // Un cycle = une longueur de foulée parcourue : les pieds ne patinent pas en marchant.
            float cycle = _bird ? Mathf.Lerp(0.42f, 1.3f, _run) : Mathf.Lerp(0.75f, 1.9f, _run);
            _phase = Mathf.Repeat(_phase + v * dt / cycle, 1f);
            float wave = Mathf.Sin(_phase * Mathf.PI * 2f);

            // Hauteur : léger rebond en marchant, vrai bond en courant.
            float bounce = (1f - Mathf.Cos(_phase * Mathf.PI * 4f)) * 0.5f;
            float leap = Mathf.Abs(Mathf.Sin(_phase * Mathf.PI));
            float hop = _move * Mathf.Lerp(bounce * 0.03f, leap * (_bird ? 0.20f : 0.16f), _run);
            float stretch = _move * Mathf.Lerp((bounce - 0.5f) * 0.05f, (leap - 0.55f) * 0.18f, _run);
            stretch += (1f - _move) * Mathf.Sin(_time * 2.2f) * 0.015f; // respiration

            // Joie : deux bonds et un tour complet.
            float spin = 0f;
            bool joyful = _joy < 1f;
            if (joyful)
            {
                _joy = Mathf.Min(1f, _joy + dt / 1.1f);
                float j = Mathf.Abs(Mathf.Sin(_joy * Mathf.PI * 2f));
                hop += j * 0.35f;
                stretch += (j - 0.4f) * 0.2f;
                spin = Mathf.SmoothStep(0f, 360f, _joy);
            }

            _lift = Mathf.Lerp(_lift, 0f, 1f - Mathf.Exp(-12f * dt));
            _model.localPosition = _modelRest + Vector3.up * (hop + _lift);
            _model.localRotation = Quaternion.Euler(0f, spin, 0f);

            // Oreilles, queue et crête réagissent avec un temps de retard (petit ressort).
            float hopVelocity = Mathf.Clamp((hop - _lastHop) / dt, -3f, 3f);
            _lastHop = hop;
            _flopVelocity += ((-hopVelocity * 16f - _flop) * 130f - _flopVelocity * 9f) * dt;
            _flop = Mathf.Clamp(_flop + _flopVelocity * dt, -50f, 50f);

            // Corps : dandinement, penché dans les virages et vers l'avant en courant.
            _lean = Mathf.Lerp(_lean, Mathf.Clamp(-turnRate * 0.05f, -10f, 10f) * _move, 1f - Mathf.Exp(-8f * dt));
            float roll = wave * (_bird ? 11f : 4.5f) * _move * (1f - 0.7f * _run) + _lean;
            float yaw = wave * (_bird ? 7f : 2.5f) * _move * (1f - 0.7f * _run);
            float pitch = _run * (_bird ? 12f : 4f + Mathf.Cos(_phase * Mathf.PI * 2f) * 6f);
            float headPitch = -wave * wave * 5f * _move, headYaw = 0f, headRoll = -roll * 0.6f;
            Vector3 headOffset = Vector3.zero;

            UpdateGesture(dt);
            if (_gesture != Gesture.None)
            {
                float g = _gestureTime / _gestureLength;
                float w = Mathf.SmoothStep(0f, 1f, Mathf.Min(g, 1f - g) * 4f) * (1f - _move);
                switch (_gesture)
                {
                    case Gesture.Eat when _bird:
                        // Trois coups de bec.
                        pitch += w * (30f + 24f * Mathf.Max(0f, Mathf.Sin(g * Mathf.PI * 8f)));
                        break;
                    case Gesture.Eat:
                        // Tête dans l'herbe, qui mâchouille.
                        headOffset = new Vector3(0f, -0.40f + Mathf.Sin(_time * 11f) * 0.015f, 0.10f) * w;
                        headPitch += w * (32f + Mathf.Sin(_time * 11f) * 5f);
                        headRoll += w * Mathf.Sin(_time * 5.5f) * 4f;
                        pitch += w * 5f;
                        break;
                    case Gesture.Look:
                        float look = Mathf.Sin(g * Mathf.PI * 2f) * _gestureSide;
                        if (_bird) { yaw += w * look * 28f; roll += w * _gestureSide * 13f; }
                        else { headYaw += w * look * 32f; headRoll += w * _gestureSide * 9f; }
                        break;
                    case Gesture.Shake:
                        float shake = Mathf.Sin(_time * 38f) * w;
                        roll += shake * 7f;
                        yaw += shake * 9f;
                        headYaw -= shake * 14f;
                        _flop = Mathf.Lerp(_flop, shake * 30f, 0.5f);
                        break;
                }
            }

            _body.Set(Vector3.zero, Quaternion.Euler(pitch, yaw, roll));
            float tall = Mathf.Clamp(1f + stretch, 0.8f, 1.25f), wide = 1f / Mathf.Sqrt(tall);
            _body.t.localScale = Vector3.Scale(_body.scale, new Vector3(wide, tall, wide));
            _head?.Set(headOffset, Quaternion.Euler(headPitch + _flop * 0.12f, headYaw, headRoll));

            _earL?.Set(Vector3.zero, Quaternion.Euler(0f, 0f, -_flop));
            _earR?.Set(Vector3.zero, Quaternion.Euler(0f, 0f, _flop));
            _crest?.Set(Vector3.zero, Quaternion.Euler(_flop * 0.6f - _run * 20f, 0f, Mathf.Sin(_time * 3f) * 3f));
            float wag = joyful ? 25f : 4f + _move * 8f;
            _tail?.Set(Vector3.zero, Quaternion.Euler(-_flop * 0.4f, Mathf.Sin(_time * (joyful ? 24f : 7f)) * wag, 0f));

            // Ailes : collées au corps en marchant, elles battent en courant ou de joie.
            float flap = Mathf.Max(joyful ? 1f : 0f, _run);
            if (_gesture == Gesture.Shake) flap = Mathf.Max(flap, 0.5f * (1f - _move));
            float wing = flap * (30f + 32f * Mathf.Sin(_time * 30f)) + _move * Mathf.Abs(wave) * 6f;
            _wingL?.Set(Vector3.zero, Quaternion.Euler(0f, 0f, -wing));
            _wingR?.Set(Vector3.zero, Quaternion.Euler(0f, 0f, wing));

            MoveLegs(cycle, joyful);
            Blink(dt);
        }

        void MoveLegs(float cycle, bool joyful)
        {
            float half = Mathf.Min(cycle * Stance * 0.5f, _bird ? 0.13f : 0.27f);
            foreach (var leg in _legs)
            {
                float p = Mathf.Repeat(_phase + Mathf.Lerp(leg.walkOffset, leg.runOffset, _run), 1f);
                float forward, raise;
                if (p < Stance) { forward = 1f - 2f * p / Stance; raise = 0f; }
                else
                {
                    float s = (p - Stance) / (1f - Stance);
                    forward = -1f + 2f * Mathf.SmoothStep(0f, 1f, s);
                    raise = Mathf.Sin(s * Mathf.PI);
                }
                forward *= _move;
                raise *= _move;
                if (joyful) raise = Mathf.Max(raise, 0.4f);

                if (_bird)
                    leg.part.Set(new Vector3(0f, raise * 0.07f, forward * half), Quaternion.Euler(raise * 28f, 0f, 0f));
                else
                    leg.part.Set(new Vector3(0f, raise * 0.07f, 0f), Quaternion.Euler(-forward * half / 0.44f * Mathf.Rad2Deg, 0f, 0f));
            }
        }

        void UpdateGesture(float dt)
        {
            if (_gesture != Gesture.None)
            {
                _gestureTime += dt;
                if (_gestureTime < _gestureLength && _move < 0.9f) return;
                _gesture = Gesture.None;
                _nextGesture = _time + Random.Range(0.8f, 3.5f);
                return;
            }
            if (_move > 0f || _joy < 1f || _time < _nextGesture) return;

            float r = Random.value;
            StartGesture(r < 0.5f ? Gesture.Eat : r < 0.85f ? Gesture.Look : Gesture.Shake);
        }

        void StartGesture(Gesture gesture)
        {
            _gesture = gesture;
            _gestureTime = 0f;
            _gestureSide = Random.value < 0.5f ? -1f : 1f;
            _gestureLength = gesture switch
            {
                Gesture.Eat => _bird ? 1.6f : 3.2f,
                Gesture.Look => 2.4f,
                _ => 0.8f,
            };
        }

        void Blink(float dt)
        {
            if (_time >= _nextBlink) { _blink = 0f; _nextBlink = _time + Random.Range(1.8f, 5.5f); }
            _blink = Mathf.Min(1f, _blink + dt / 0.16f);
            float open = Mathf.Max(0.08f, Mathf.Abs(_blink * 2f - 1f));
            ScaleEye(_eyeL, open);
            ScaleEye(_eyeR, open);
        }

        static void ScaleEye(Part eye, float open)
        {
            if (eye != null) eye.t.localScale = Vector3.Scale(eye.scale, new Vector3(1f, open, 1f));
        }
    }
}

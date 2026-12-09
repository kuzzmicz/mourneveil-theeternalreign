using System.Collections.Generic;
using UnityEngine;

namespace Mourneveil
{
    // Reusable portrait resolver. Own one instance per dialogue controller.
    public sealed class DialoguePortraitLibrary : System.IDisposable
    {
        private readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        private readonly List<Sprite> generated = new List<Sprite>();

        public Sprite Get(string character, DialogueEmotion emotion)
        {
            Sprite result = Load(character + "/" + emotion);
            return result != null || emotion == DialogueEmotion.Neutral
                ? result : Load(character + "/Neutral");
        }

        private Sprite Load(string key)
        {
            Sprite result;
            if (cache.TryGetValue(key, out result)) return result;
            string path = "Mourneveil/Portraits/" + key;
            result = Resources.Load<Sprite>(path);
            if (result == null)
            {
                Texture2D texture = Resources.Load<Texture2D>(path);
                if (texture != null)
                {
                    result = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                        new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                    generated.Add(result);
                }
            }
            cache[key] = result;
            return result;
        }

        public void Dispose()
        {
            foreach (Sprite sprite in generated)
                if (sprite != null) Object.Destroy(sprite);
            generated.Clear();
            cache.Clear();
        }
    }
}

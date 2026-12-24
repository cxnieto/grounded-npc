using UnityEngine;

namespace GroundedNpc
{
    /// Who a character is and what it can sense.
    [CreateAssetMenu(menuName = "Grounded NPC/Persona")]
    public class PersonaCard : ScriptableObject
    {
        public Persona persona = new Persona();
    }
}

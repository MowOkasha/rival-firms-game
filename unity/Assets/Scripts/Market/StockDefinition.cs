using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Data-driven configuration for one tradeable stock on the shared Rival Firms market.
    /// </summary>
    [CreateAssetMenu(menuName = "Rival Firms/Stock Definition", fileName = "Stock_")]
    public class StockDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string ticker = "BEAN";
        public string companyName = "BeanCorp";
        public string tagline = "Industrial coffee & questionable legumes";
        public Color accentColor = Color.white;

        [Header("Pricing")]
        public float basePrice = 100f;
        [Range(0.005f, 0.25f)]
        public float volatility = 0.03f;

        [Header("Insider Tip Templates")]
        [TextArea(2, 4)]
        public string[] positiveTipTemplates;

        [TextArea(2, 4)]
        public string[] negativeTipTemplates;
    }
}

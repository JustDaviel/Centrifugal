// https://discussions.unity.com/t/tint-multiple-targets-with-single-button/556754/11

using UnityEngine;
using UnityEngine.UI;

public class MultiImageTargetGraphics : MonoBehaviour
{
    [SerializeField] private Graphic[] targetGraphics;

    public Graphic[] GetTargetGraphics => targetGraphics;
}
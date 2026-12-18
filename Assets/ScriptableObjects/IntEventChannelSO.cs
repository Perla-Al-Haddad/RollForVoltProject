using UnityEngine;
using UnityEngine.Events;

[CreateAssetMenu(fileName = "IntEventChannelSO", menuName = "Scriptable Objects/Int Event Channel")]
public class IntEventChannelSO : ScriptableObject
{
    public UnityAction<int> onEventRaised;

    public void RaisedEvent(int value)
    {
        if (onEventRaised != null)
        {
            onEventRaised.Invoke(value);
        }
    }
}

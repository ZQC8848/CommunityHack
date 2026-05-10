using System.Collections;
using System.Collections.Generic;
using UnityEngine;
namespace PixPlays.ElementalVFX
{
    public class BaseVfx : MonoBehaviour
    {
        [SerializeField] float _SafetyDestroy; //Destroy the object after a certan time in case user error keeps it active.
        [SerializeField] float _DestoyDelay; //Wait for effect to finish stopping before destroying the GameObject
        protected VfxData _data;
        public virtual void Play(VfxData data)
        {
            _data = data;
            if (_data.Duration > _SafetyDestroy)
            {
                _SafetyDestroy += _data.Duration;//Offset the safety destroy by the duration if bigger;
            }
            Destroy(gameObject, _SafetyDestroy);
            Invoke(nameof(Stop), _data.Duration);
            StopAllCoroutines();
        }

        public virtual void Stop()
        {
            StopAllCoroutines();
            Destroy(gameObject, _DestoyDelay);
        }

        /// <summary>
        /// 更新特效的实时 Source / Target 坐标。
        /// 委托给 VfxData.UpdatePositions()，BeamVfx 等持续型特效的协程会在
        /// 下一次迭代中自动读取新值，无需重新 Play()。
        /// 仅对以 Vector3 构造的 VfxData 有效（Transform 引用模式忽略）。
        /// </summary>
        public void UpdateLivePositions(Vector3 source, Vector3 target)
        {
            _data?.UpdatePositions(source, target);
        }
    }
}
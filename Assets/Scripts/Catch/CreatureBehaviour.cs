using Mothlight.Data;
using UnityEngine;

namespace Mothlight.Catch
{
    public class CreatureBehaviour : MonoBehaviour
    {
        protected CatchContext Context { get; private set; }

        protected bool IsActive => Context != null && Context.IsActive;

        public virtual RuneType CurrentRune
        {
            get
            {
                if (Context == null)
                {
                    return RuneType.Circle;
                }

                return Context.Creature != null ? Context.Creature.RuneType : Context.FallbackRune;
            }
        }

        public virtual float ThresholdOffset => 0f;

        public virtual bool ShowRuneHint => false;

        public virtual string StatusSuffix => null;

        public void Begin(CatchContext context)
        {
            Context = context;
            OnBegin();
        }

        public virtual int GetMaxAttempts(int defaultAttempts) => defaultAttempts;

        public virtual AttemptOutcome EvaluateAttempt(bool runeCorrect)
        {
            return runeCorrect ? AttemptOutcome.Caught() : AttemptOutcome.Miss();
        }

        public virtual void OnStrokeStarted()
        {
        }

        public virtual void End(bool caught)
        {
            StopAllCoroutines();
            if (Context?.View != null)
            {
                Context.View.ClearTint();
            }
        }

        protected virtual void OnBegin()
        {
        }
    }
}

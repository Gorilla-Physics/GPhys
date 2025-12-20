using UnityEngine;
using GPhys.Abstracts;
using GPhys.Types.Navigation;
using GPhys.Types.Navigation;

namespace GPhys.Types.Objects
{
    public class NavigatingNPC : GNPC
    {
        private float patrolRadius = 10f;
        private float waitTimeAtDestination = 3f;
        private Transform[] patrolPoints;

        private int currentPatrolIndex = 0;
        private float waitTimer = 0f;
        private bool isWaiting = false;

        protected override void Start()
        {
            base.Start();
            InitializeNavigation();

            ScheduleTask(StartPatrolling, 1f);
        }

        protected override void Think()
        {
            UpdateNavigation();

            if (isWaiting)
            {
                waitTimer += Time.deltaTime;
                if (waitTimer >= waitTimeAtDestination)
                {
                    isWaiting = false;
                    waitTimer = 0f;
                    MoveToNextPatrolPoint();
                }
            }
            else if (HasReachedDestination())
            {
                isWaiting = true;
            }
        }

        private void StartPatrolling()
        {
            if (PhysicsNavigation.Instance == null || !PhysicsNavigation.Instance.IsGenerated)
            {
                Debug.LogWarning($"{name}: Navigation not ready, retrying in 2 seconds");
                ScheduleTask(StartPatrolling, 2f);
                return;
            }

            if (patrolPoints != null && patrolPoints.Length > 0)
            {
                MoveToNextPatrolPoint();
            }
            else
            {
                Vector3 randomPoint = transform.position + Random.insideUnitSphere * patrolRadius;
                randomPoint.y = transform.position.y;    

                if (NavigateTo(randomPoint))
                {
                    Debug.Log($"{name}: Moving to random patrol point: {randomPoint}");
                }
            }
        }

        private void MoveToNextPatrolPoint()
        {
            if (patrolPoints != null && patrolPoints.Length > 0)
            {
                Vector3 target = patrolPoints[currentPatrolIndex].position;
                currentPatrolIndex = (currentPatrolIndex + 1) % patrolPoints.Length;

                if (NavigateTo(target))
                {
                    Debug.Log($"{name}: Moving to patrol point {currentPatrolIndex}: {target}");
                }
                else
                {
                    Debug.LogWarning($"{name}: Could not navigate to patrol point {target}");
                    ScheduleTask(MoveToNextPatrolPoint, 2f);
                }
            }
        }

        protected override void OnNavigationDestinationReached()
        {
            base.OnNavigationDestinationReached();
            Debug.Log($"{name}: Reached destination, waiting for {waitTimeAtDestination} seconds");
        }

        protected override void OnNavigationPathNotFound()
        {
            base.OnNavigationPathNotFound();
            ScheduleTask(StartPatrolling, 2f);
        }

        protected override void HandleStateChange()
        {
        }

        public override string GetCurrentState()
        {
            if (isWaiting)
                return "Waiting";
            else if (HasNavigationTarget())
                return "Patrolling";
            else
                return "Idle";
        }

        public override void HandleForceChangeState(string newState)
        {
        }

        protected override void OnDie()
        {
            StopNavigation();
        }
    }
}

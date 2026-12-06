using NUnit.Framework;
using UnityEngine;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Linq;

public class EnemySpawner : MonoBehaviour
{
    [Header("Enemy Array")]
    [Tooltip("Place your EnemyDefinition scriptable objects that you would like to spawn randomly here\n If your enemies are not spawning, but your enemiesToSpawn list is filling up, you probably do not have enough spawn points in the randonm spawn point array")]
    [SerializeField] private EnemyDefinitions[] spawnableEnemies;

    [Header("Enemy Random Spawn Array")]
    [Tooltip("Create GameObject in world and drag it here to set it for a list of random spawn points")]
    [SerializeField] private Transform[] randomSpawnPoints;

    [Header("Set Enemy Array")]
    [Tooltip("Place an enemy here if it is guaranteed to spawn, at the same index in this array as the setSpawnPoints array")]
    [SerializeField] private EnemyDefinitions[] setSpawnEnemies;

    [Header("Enemy Set Spawn Array")]
    [Tooltip("Create GameObject in world and drag it here at same index as the enemy you would like to spawn with this transform")]
    [SerializeField] private Transform[] setSpawnPoints;

    [SerializeField] private List<EnemyDefinitions> enemiesToSpawn = new List<EnemyDefinitions>(); //list of the enemies that we want to spawn

    [Header("Planet Variables")]
    [SerializeField] private int totalPlanetBudget;
    private int totalBudgetUsed;

    private void Start()
    {
        FillSpawnList();
    }

    private void FillSpawnList() //fills up list of enemiesToSpawn
    {
        if (spawnableEnemies.Length == 0) { SpawnEnemies(); Debug.Log("bruh"); return; }
        RandomizeEnemyInBudget();
    }

    private void RandomizeEnemyInBudget()
    {
        int randEnemy = Random.Range(0, spawnableEnemies.Length);

        if ((spawnableEnemies[randEnemy].cost + totalBudgetUsed) <= totalPlanetBudget) //if cost + used budget is less than total budget, enemy is good to add to spawn list
        {
            enemiesToSpawn.Add(spawnableEnemies[randEnemy]);
            totalBudgetUsed += spawnableEnemies[randEnemy].cost;
            RandomizeEnemyInBudget();
        }

        else
        {
            CheckIfAnyCanSpawn();
        }

        return;
    }

    private void CheckIfAnyCanSpawn() //this is checking if any other enemies can spawn
    {
        Debug.Log("bruh");
        List<int> canSpawnList = new List<int>();
        for (int i = 0; i < spawnableEnemies.Length; i++)
        {
            if ((spawnableEnemies[i].cost + totalBudgetUsed) <= totalPlanetBudget)
            {
                canSpawnList.Add(i);
                totalBudgetUsed += spawnableEnemies[i].cost;
            }
        }
        if (canSpawnList.Count == 1) //if only one enemy can spawn, add it to the list and spawn all enemies, because we know none else fit in the budget
        {
            enemiesToSpawn.Add(spawnableEnemies[canSpawnList[0]]);
            SpawnEnemies();
            return;
        }

        if (canSpawnList.Count > 1) //if more than one enemy fits in budget still, add one at random and check to see if any more can spawn
        {
            int tmp = Random.Range(0, canSpawnList.Count);
            enemiesToSpawn.Add(spawnableEnemies[canSpawnList[tmp]]);
            totalBudgetUsed += spawnableEnemies[tmp].cost;
            CheckIfAnyCanSpawn();
        }

        else //if zero can fit in budget, spawn enemies
        {
            SpawnEnemies();
            return;
        }
    }

    private void SpawnEnemies()
    {
        int totalToSpawn = enemiesToSpawn.Count;

        if (totalToSpawn > randomSpawnPoints.Length) //if there are more enemies to spawn then spawn points, do not continue or it will break
        {
            Debug.Log("Please add more spawn points to Random Spawn Points array");
            return;
        }

        List<Transform> availableSpawnPoints = new List<Transform>(randomSpawnPoints); //copies array into list so we can modify the used spawns

        for (int i = 0; i < totalToSpawn; i++) //loops through what can spawn and spawns them all at random points
        {
            int tmpSpawn = Random.Range(0, availableSpawnPoints.Count);

            Transform spawnTrans = availableSpawnPoints[tmpSpawn];

            Instantiate(enemiesToSpawn[i].prefab, spawnTrans.position, spawnTrans.rotation);

            availableSpawnPoints.RemoveAt(tmpSpawn);
        }

        int setToSpawn = setSpawnEnemies.Length;
        for (int i = 0; i < setToSpawn; i++) //loops through what can spawn and spawns them all at random points
        {
            Transform spawnTrans = setSpawnPoints[i];

            Instantiate(setSpawnEnemies[i].prefab, spawnTrans.position, spawnTrans.rotation);
        }

    }
}

pipeline {
    agent any

    environment {
        IMAGE_NAME = 'foodorder-server'
        DEPLOYMENT = 'foodorder-server'
        CONTAINER  = 'server'
        ORDER_DB_CONNECTION = 'Server=localhost,14334;Database=FoodOrderDb;User Id=sa;Password=FoodOrder_Strong2026!;TrustServerCertificate=True;'
        PRIMARY_DB_CONNECTION = 'Server=localhost,14334;Database=FoodOrderPrimaryDb;User Id=sa;Password=FoodOrder_Strong2026!;TrustServerCertificate=True;'
        REPLICA_DB_CONNECTION = 'Server=localhost,14334;Database=FoodOrderReplicaDb;User Id=sa;Password=FoodOrder_Strong2026!;TrustServerCertificate=True;'
    }

    stages {
        stage('Checkout') {
            steps {
                checkout scm
            }
        }

        stage('Restore') {
            steps {
                bat 'dotnet restore FoodOrderApp/Server/Server.csproj'
                bat 'dotnet restore FoodOrderApp/Tests/Tests.csproj'
            }
        }

        stage('Build') {
            steps {
                bat 'dotnet build FoodOrderApp/Server/Server.csproj --configuration Release --no-restore'
                bat 'dotnet build FoodOrderApp/Tests/Tests.csproj --configuration Release --no-restore'
            }
        }

        stage('Test') {
            steps {
                bat 'dotnet test FoodOrderApp/Tests/Tests.csproj --configuration Release --no-build --logger "trx"'
            }
        }

        stage('Package') {
            steps {
                bat "docker build -t %IMAGE_NAME%:%BUILD_NUMBER% -t %IMAGE_NAME%:latest FoodOrderApp/Server"
            }
        }

        stage('Deploy') {
            steps {
                bat "kubectl set image deployment/%DEPLOYMENT% %CONTAINER%=%IMAGE_NAME%:%BUILD_NUMBER%"
                bat "kubectl rollout status deployment/%DEPLOYMENT%"
                bat 'kubectl get deployments'
                bat 'kubectl get pods'
            }
        }
    }
}

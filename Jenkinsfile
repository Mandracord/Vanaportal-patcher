pipeline {
    agent { label 'windows' }
    options {
        skipDefaultCheckout()
        disableConcurrentBuilds(abortPrevious: true)
        buildDiscarder(logRotator(numToKeepStr: '10', artifactNumToKeepStr: '5'))
    }
    triggers { githubPush() }
    stages {
        stage('Checkout') {
            steps {
                deleteDir()
                script {
                    def revision = checkout scm
                    if (revision.GIT_BRANCH != 'origin/main' && revision.GIT_BRANCH != 'main') {
                        error 'Release job requires main'
                    }
                    env.RELEASE_SHA = revision.GIT_COMMIT
                }
            }
        }
        stage('Build Microsoft Store package') {
            steps { pwsh './ci/store.ps1' }
        }
        stage('Build standalone MSI') {
            steps { pwsh './ci/standalone.ps1' }
        }
        stage('Publish GitHub release') {
            steps {
                withCredentials([usernamePassword(credentialsId: 'github-release', usernameVariable: 'GH_USER', passwordVariable: 'GH_TOKEN')]) {
                    pwsh './ci/publish.ps1'
                }
            }
        }
    }
    post {
        success { archiveArtifacts artifacts: 'release-assets/*', fingerprint: true }
        cleanup { deleteDir() }
    }
}

pipeline {
    agent { label 'windows' }
    options {
        skipDefaultCheckout()
        disableConcurrentBuilds()
        buildDiscarder(logRotator(numToKeepStr: '10', artifactNumToKeepStr: '5'))
    }
    triggers { pollSCM('H/5 * * * *') }
    stages {
        stage('Checkout') {
            steps { deleteDir(); checkout scm }
        }
        stage('Build Microsoft Store package') {
            steps { pwsh './ci/store.ps1' }
        }
    }
    post {
        success { archiveArtifacts artifacts: 'release-assets/*.msixupload', fingerprint: true }
        cleanup { deleteDir() }
    }
}

import SwiftUI

struct GeminiAuthView: View {
    let geminiProvider: GeminiProvider
    let onComplete: () -> Void
    let onCancel: () -> Void

    private let installURL = URL(string: "https://antigravity.google/docs/cli-getting-started")!
    private let guideURL = URL(string: "https://github.com/akachun/token-viewer#antigravity-cli-연동")!

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            Text("Antigravity CLI 연결")
                .font(.headline)
            Text("이 Mac에 Antigravity CLI 1.5.22 이상을 설치하세요. 터미널에서 agy를 실행하고 Google AI 계정으로 로그인한 뒤 아래 버튼을 누르세요.")
                .fixedSize(horizontal: false, vertical: true)
            HStack(spacing: 16) {
                Link("CLI 설치 가이드", destination: installURL)
                Link("자동 표시 설정", destination: guideURL)
            }
            HStack {
                Spacer()
                Button("취소", action: onCancel)
                    .keyboardShortcut(.cancelAction)
                Button("연결 및 조회") {
                    geminiProvider.enable()
                    onComplete()
                }
                .keyboardShortcut(.defaultAction)
            }
        }
        .padding(20)
        .frame(width: 440)
    }
}

-- 감액율 기본정보 (메인화면 수납정보의 감액율 콤보박스 목록)
CREATE TABLE `wb_bbasminusrate` (
  `SeqNo`      int          NOT NULL AUTO_INCREMENT COMMENT '일련번호',
  `RateNm`     varchar(50)  DEFAULT NULL COMMENT '감액율 명칭',
  `MinusRate`  decimal(5,2) NOT NULL     COMMENT '감액율(%)',
  `SortSeq`    int          DEFAULT 0    COMMENT '표시순서',
  `UseYn`      char(1)      DEFAULT 'Y'  COMMENT '사용여부',
  `RegDate`    varchar(8)   DEFAULT NULL COMMENT '생성일자',
  `RegTime`    varchar(6)   DEFAULT NULL COMMENT '생성시간',
  `ModifyDate` varchar(8)   DEFAULT NULL COMMENT '수정일자',
  `ModifyTime` varchar(6)   DEFAULT NULL COMMENT '수정시간',
  PRIMARY KEY (`SeqNo`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci COMMENT='감액율 기본정보';

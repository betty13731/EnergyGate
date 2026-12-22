<?php

class Zend_View_Helper_GetZoneColor extends Zend_View_Helper_Abstract
{
    public function getZoneColor($dts)
    {
        $result = 'FFFFFF';
 return $result;//number_format($num/1000,4);

        //echo $dts;
        //Zend_Debug::dump(date('H:i:s',strtotime($dts)),'ffff');
        //Zend_Debug::dump($this->view->zones,'gee');
        foreach ($this->view->zones as $zone){

        $endDate = (int)date('H',strtotime("+1 hours",strtotime($zone["time_end"])));

        if ($endDate == 0 ) { $endDate = 24; }

        if ( ((int)date('H',strtotime("+1 hours",strtotime($dts))) >= (int)date('H',strtotime("+1 hours",strtotime($zone["time_beg"])))) 
           && ((int)date('H',strtotime("+1 hours",strtotime($dts))) < $endDate))
        { $result = ($zone["color"]=="" ? $result : $zone["color"]); }
        //Zend_Debug::dump((int)date('H',strtotime("+1 hours",strtotime($dts))),'ffff');
        //Zend_Debug::dump((int)date('H',strtotime("+1 hours",strtotime($zone["time_beg"]))),'fff1'); 
        }
 
        return $result;//number_format($num/1000,4);
    }
}